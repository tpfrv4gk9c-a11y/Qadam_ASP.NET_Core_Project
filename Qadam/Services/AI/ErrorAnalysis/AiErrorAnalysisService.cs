using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.AI;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Options;
using Qadam.Services.AI.Context;
using Qadam.Services.AI.Prompts;
using Qadam.Services.AI.Providers;
using Qadam.Services.AI.Usage;
using Qadam.Services.AI.Validation;
using Qadam.Services.Common;
using Qadam.Services.Gamification;

namespace Qadam.Services.AI.ErrorAnalysis;

public enum AnalysisOutcome { Completed, Cached, InProgress, AllCorrect, Failed }

public sealed record AnalysisResult(AnalysisOutcome Outcome, string? Message = null);

public sealed record AnalysisMaterialLink(int ResourceId, string Title, string Topic);

/// <summary>Талдау беті үшін: attempt (тек иесінікі), соңғы талдау күйі және валидацияланған нәтиже.</summary>
public sealed record ErrorAnalysisPage(TestAttempt Attempt, int CourseId, IReadOnlyList<AttemptAnswer> IncorrectAnswers, AiAnalysis? Analysis, ErrorAnalysisOutput? Output,
    IReadOnlyDictionary<int, AnalysisMaterialLink> Materials, bool HasConsent, bool AiAvailable, string? UnavailableReason, AiQuotaInfo Quota,
    int ReanalysisRemaining, int OmittedQuestions)
{
    public bool AllCorrect => IncorrectAnswers.Count == 0;
}

public interface IAiErrorAnalysisService
{
    Task<ErrorAnalysisPage?> GetPageAsync(string studentId, Guid attemptId, CancellationToken cancellationToken = default);
    Task<AnalysisResult?> AnalyzeAsync(string studentId, Guid attemptId, bool reanalyze, CancellationToken cancellationToken = default);
}

/// <summary>
/// Тест қателерін AI арқылы талдау.
/// - тек иесінің аяқталған attempt-і; дұрыс жауаптар тек attempt snapshot-ынан;
/// - барлығы дұрыс болса AI шақырылмайды;
/// - кэш: InputHash = SHA-256(student, attempt, snapshot контекст хэші, prompt нұсқасы, модель, тіл); reload жаңа сұраныс жібермейді;
/// - параллель сұраныстан қорғаныс: Pending/Completed бойынша partial UNIQUE + BEGIN IMMEDIATE ішінде тексеру және квота резерві;
/// - AI бағаны өзгертпейді (attempt-ке тек оқу); сәтсіз жауап Completed болып сақталмайды.
/// </summary>
public sealed class AiErrorAnalysisService(ApplicationDbContext db, AiContextBuilder contexts, AiExecutor executor, IAiUsageService usage,
    IAiConsentService consent, AiAvailability availability, IOptions<AiOptions> options, LearningClock clock) : IAiErrorAnalysisService
{
    public const string Language = "kk";
    public const string AnalysisType = "test-error-analysis";
    private static readonly ErrorAnalysisPromptV1 Prompt = ErrorAnalysisPromptV1.Instance;

    public async Task<ErrorAnalysisPage?> GetPageAsync(string studentId, Guid attemptId, CancellationToken cancellationToken = default)
    {
        var built = await contexts.BuildErrorAnalysisAsync(studentId, attemptId, cancellationToken);
        if (built is null) return null;
        var (attempt, context) = built.Value;
        var hash = CacheKey(studentId, attempt.Id, context.Hash);
        var analyses = await db.AiAnalyses.AsNoTracking().Where(x => x.UserId == studentId && x.TestAttemptId == attempt.Id && x.Type == AnalysisType)
            .OrderByDescending(x => x.Id).ToListAsync(cancellationToken);
        // Ағымдағы кэш кілті бойынша дайын талдау; болмаса соңғы әрекет (pending/failed) күйі.
        var analysis = analyses.FirstOrDefault(x => x.InputHash == hash && x.Status == AiRequestStatus.Completed)
                       ?? analyses.FirstOrDefault(x => x.InputHash == hash);
        ErrorAnalysisOutput? output = null;
        if (analysis is { Status: AiRequestStatus.Completed } && analysis.Result.Length > 0)
            output = JsonSerializer.Deserialize<ErrorAnalysisOutput>(analysis.Result, AiContextBuilder.Json);

        var ids = output?.Mistakes.SelectMany(m => m.RecommendedResourceIds).Distinct().ToList() ?? [];
        // Көрсету кезінде де қайта тексеру: материал кейін архивтелсе, сілтеме көрсетілмейді.
        var materials = await db.Resources.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published
                        && x.Topic.Course.Enrollments.Any(e => e.StudentId == studentId))
            .Select(x => new AnalysisMaterialLink(x.Id, x.Title, x.Topic.Title)).ToDictionaryAsync(x => x.ResourceId, cancellationToken);
        var incorrect = attempt.Answers.Where(x => !x.IsCorrect).ToList();
        var snapshot = AttemptSnapshotSerializer.Deserialize(attempt.QuestionsSnapshotJson).ToDictionary(x => x.QuestionId, x => x.Order);
        incorrect = incorrect.OrderBy(x => snapshot.GetValueOrDefault(x.QuestionId, int.MaxValue)).ThenBy(x => x.Id).ToList();
        var reanalyses = analyses.Count(x => x.Status == AiRequestStatus.Expired && x.ErrorCategory == AiErrorCategory.None);
        return new ErrorAnalysisPage(attempt, attempt.Test.CourseId, incorrect, analysis, output, materials,
            await consent.HasConsentAsync(studentId, cancellationToken), availability.IsAvailable, availability.UnavailableReason,
            await usage.GetQuotaAsync(studentId, cancellationToken), Math.Max(0, options.Value.MaxReanalysisPerAttempt - reanalyses),
            context.Data.OmittedIncorrectQuestions);
    }

    public async Task<AnalysisResult?> AnalyzeAsync(string studentId, Guid attemptId, bool reanalyze, CancellationToken cancellationToken = default)
    {
        var built = await contexts.BuildErrorAnalysisAsync(studentId, attemptId, cancellationToken);
        if (built is null) return null; // бөтен, жоқ немесе аяқталмаған attempt → 404
        var (attempt, context) = built.Value;
        if (context.Data.IncorrectQuestions.Count == 0 && context.Data.OmittedIncorrectQuestions == 0)
            return new AnalysisResult(AnalysisOutcome.AllCorrect, "Қате жауаптар жоқ — талдау қажет емес.");
        await consent.EnsureReadyAsync(availability, studentId, cancellationToken);

        var hash = CacheKey(studentId, attempt.Id, context.Hash);
        AiAnalysis pending;
        int reservation;
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var active = await db.AiAnalyses.Where(x => x.UserId == studentId && x.TestAttemptId == attempt.Id && x.InputHash == hash
                                                        && (x.Status == AiRequestStatus.Pending || x.Status == AiRequestStatus.Completed))
                .ToListAsync(cancellationToken);
            var completed = active.FirstOrDefault(x => x.Status == AiRequestStatus.Completed);
            if (active.Any(x => x.Status == AiRequestStatus.Pending && x.CreatedAt >= DateTime.UtcNow.AddMinutes(-options.Value.PendingTimeoutMinutes)))
                return new AnalysisResult(AnalysisOutcome.InProgress, "Талдау орындалуда. Бірнеше секундтан кейін бетті жаңартыңыз.");
            foreach (var stale in active.Where(x => x.Status == AiRequestStatus.Pending))
            {
                stale.Status = AiRequestStatus.Expired;
                stale.ErrorCategory = AiErrorCategory.Timeout;
            }
            if (completed is not null && !reanalyze)
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                await usage.LogCacheHitAsync(studentId, AiFeature.ErrorAnalysis, cancellationToken);
                return new AnalysisResult(AnalysisOutcome.Cached);
            }
            if (completed is not null)
            {
                var used = await db.AiAnalyses.CountAsync(x => x.UserId == studentId && x.TestAttemptId == attempt.Id
                                                               && x.Status == AiRequestStatus.Expired && x.ErrorCategory == AiErrorCategory.None, cancellationToken);
                if (used >= options.Value.MaxReanalysisPerAttempt)
                    throw BusinessRule.Violation("Бұл тест әрекетін қайта талдау лимиті таусылды.");
                completed.Status = AiRequestStatus.Expired; // тарих сақталады; ErrorCategory.None = «қайта талдау арқылы ауыстырылды»
            }

            reservation = await usage.ReserveAsync(studentId, AiFeature.ErrorAnalysis, cancellationToken);
            pending = new AiAnalysis
            {
                UserId = studentId, TestAttemptId = attempt.Id, Type = AnalysisType, Status = AiRequestStatus.Pending,
                InputHash = hash, PromptVersion = Prompt.Version, Model = options.Value.Model, Provider = executor.ProviderName, Language = Language,
                InputSummary = $"Тест: {AiContextBuilder.Trim(attempt.TestTitleSnapshot, 120)}; қате: {context.Data.IncorrectQuestions.Count + context.Data.OmittedIncorrectQuestions}/{context.Data.TotalQuestions}; талданды: {context.Data.IncorrectQuestions.Count}; {Prompt.Version}"
            };
            db.AiAnalyses.Add(pending);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Partial UNIQUE: басқа сұраныс дәл осы кілтпен бастап қойған.
                return new AnalysisResult(AnalysisOutcome.InProgress, "Талдау орындалуда. Бірнеше секундтан кейін бетті жаңартыңыз.");
            }
            await transaction.CommitAsync(cancellationToken);
        }

        // Provider шақыруы — транзакциядан тыс (SQLite құлпы ұсталмайды).
        var questionIds = context.Data.IncorrectQuestions.Select(x => x.QuestionId).ToHashSet();
        var materialIds = context.Data.Materials.Select(x => x.ResourceId).ToHashSet();
        try
        {
            var result = await executor.ExecuteAsync(reservation, AiPromptBuilder.Build(Prompt, AiFeature.ErrorAnalysis, context.Json),
                content => AiResponseValidator.ValidateErrorAnalysis(AiResponseValidator.Parse<ErrorAnalysisOutput>(content), questionIds, materialIds),
                cancellationToken);
            var json = JsonSerializer.Serialize(result.Value, AiContextBuilder.Json);
            if (json.Length > 12000) throw new AiProviderException(AiErrorCategory.ValidationFailed);
            await db.AiAnalyses.Where(x => x.Id == pending.Id && x.Status == AiRequestStatus.Pending).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, AiRequestStatus.Completed)
                .SetProperty(x => x.Result, json)
                .SetProperty(x => x.Model, result.Model)
                .SetProperty(x => x.InputTokens, result.Usage.InputTokens)
                .SetProperty(x => x.OutputTokens, result.Usage.OutputTokens)
                .SetProperty(x => x.TotalTokens, result.Usage.TotalTokens)
                .SetProperty(x => x.CompletedAt, clock.UtcNow), CancellationToken.None);
            return new AnalysisResult(AnalysisOutcome.Completed);
        }
        catch (AiProviderException ex)
        {
            var status = ex.Category == AiErrorCategory.Cancelled ? AiRequestStatus.Cancelled : AiRequestStatus.Failed;
            await db.AiAnalyses.Where(x => x.Id == pending.Id).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, status).SetProperty(x => x.ErrorCategory, ex.Category), CancellationToken.None);
            return new AnalysisResult(AnalysisOutcome.Failed, ex.Message);
        }
    }

    private string CacheKey(string studentId, int attemptId, string contextHash) =>
        AiContextBuilder.Hash(studentId, attemptId.ToString(), contextHash, Prompt.Version, options.Value.Model, Language);
}
