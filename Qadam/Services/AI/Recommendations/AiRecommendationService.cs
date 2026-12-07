using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.AI;
using Qadam.Models.Common;
using Qadam.Options;
using Qadam.Services.AI.Context;
using Qadam.Services.AI.Prompts;
using Qadam.Services.AI.Providers;
using Qadam.Services.AI.Usage;
using Qadam.Services.AI.Validation;
using Qadam.Services.Gamification;

namespace Qadam.Services.AI.Recommendations;

public sealed record RecommendationCard(int Id, int ResourceId, string ResourceTitle, string TopicTitle, string CourseTitle, RecommendationPriority Priority,
    RecommendationPurpose Purpose, string Reason, string? LearningGoal, RecommendationStatus Status, DateTime CreatedAt);

/// <summary>AI жоқ/келісім жоқ кезде көрсетілетін «Жүйелік ұсыным» (AI емес, детерминистік).</summary>
public sealed record SystemRecommendation(int ResourceId, string ResourceTitle, string TopicTitle, string CourseTitle, bool Review, string Reason);

public sealed record RecommendationsPage(IReadOnlyList<RecommendationCard> Active, string? Summary, DateTime? GeneratedAt, string? Model,
    IReadOnlyList<SystemRecommendation> SystemRecommendations, IReadOnlyList<WeakTopic> WeakTopics, bool HasEnrollments, bool HasLearningData,
    bool HasConsent, bool AiAvailable, string? UnavailableReason, AiQuotaInfo? Quota);

public enum RecommendationOutcome { Generated, Cached, NoEnrollments, NoCandidates, Failed }

public sealed record RecommendationResult(RecommendationOutcome Outcome, string? Message = null, int Count = 0);

public interface IAiRecommendationService
{
    Task<RecommendationsPage> GetPageAsync(string studentId, CancellationToken cancellationToken = default);
    Task<RecommendationResult> GenerateAsync(string studentId, CancellationToken cancellationToken = default);
    /// <summary>Ұсынысты «ашылды» деп белгілейді және сабақ id-ін қайтарады (XP бермейді). Жарамсыз болса null.</summary>
    Task<int?> OpenAsync(string studentId, int recommendationId, CancellationToken cancellationToken = default);
    Task<bool> DismissAsync(string studentId, int recommendationId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Екі кезеңді ұсыныс: (1) сервер DB-дан студентке қолжетімді кандидаттарды таңдайды (<see cref="ILearningInsightsService"/>);
/// (2) AI тек сол кандидаттардан 3–5 материал таңдап, себебін түсіндіреді. AI берген id кандидаттардан тыс болса — еленеді.
/// URL-ді AI бермейді: сілтеме серверде MVC route арқылы құрылады. Тарих сақталады (ескілері Expired).
/// </summary>
public sealed class AiRecommendationService(ApplicationDbContext db, AiContextBuilder contexts, ILearningInsightsService insights, AiExecutor executor,
    IAiUsageService usage, IAiConsentService consent, AiAvailability availability, IOptions<AiOptions> options, LearningClock clock) : IAiRecommendationService
{
    public const string RecommendationType = "ai-material";
    private static readonly RecommendationPromptV1 Prompt = RecommendationPromptV1.Instance;

    public async Task<RecommendationsPage> GetPageAsync(string studentId, CancellationToken cancellationToken = default)
    {
        await RefreshStatusesAsync(studentId, cancellationToken);
        var active = await db.Recommendations.AsNoTracking()
            .Where(x => x.UserId == studentId && x.ResourceId != null && (x.Status == RecommendationStatus.Active || x.Status == RecommendationStatus.Opened))
            .OrderBy(x => x.Priority).ThenBy(x => x.Id)
            .Select(x => new
            {
                Card = new RecommendationCard(x.Id, x.ResourceId!.Value, x.Resource!.Title, x.Resource.Topic.Title, x.Resource.Topic.Course.Title, x.Priority, x.Purpose,
                    x.Content, x.LearningGoal, x.Status, x.CreatedAt),
                x.BatchSummary, x.Model
            }).ToListAsync(cancellationToken);
        var snapshot = await insights.GetSnapshotAsync(studentId, 6, cancellationToken: cancellationToken);
        var hasConsent = await consent.HasConsentAsync(studentId, cancellationToken);
        return new RecommendationsPage(active.Select(x => x.Card).ToList(), active.FirstOrDefault()?.BatchSummary, active.MaxBy(x => x.Card.CreatedAt)?.Card.CreatedAt,
            active.FirstOrDefault()?.Model, SystemRecommendations(snapshot), snapshot.WeakTopics, snapshot.HasEnrollments, snapshot.HasLearningData,
            hasConsent, availability.IsAvailable, availability.UnavailableReason, await usage.GetQuotaAsync(studentId, cancellationToken));
    }

    public async Task<RecommendationResult> GenerateAsync(string studentId, CancellationToken cancellationToken = default)
    {
        await consent.EnsureReadyAsync(availability, studentId, cancellationToken);
        var (snapshot, context) = await contexts.BuildRecommendationAsync(studentId, cancellationToken);
        if (!snapshot.HasEnrollments)
            return new RecommendationResult(RecommendationOutcome.NoEnrollments, "Жеке ұсыныс үшін алдымен курсқа тіркеліңіз. Оқу тарихыңыз әлі жоқ.");
        if (snapshot.Candidates.Count == 0)
            return new RecommendationResult(RecommendationOutcome.NoCandidates, "Ұсынатын жаңа материал жоқ: тіркелген курстардағы материалдар аяқталған, әлсіз тақырып табылмады.");

        var hash = AiContextBuilder.Hash(studentId, context.Hash, Prompt.Version, options.Value.Model, "kk");
        await RefreshStatusesAsync(studentId, cancellationToken);
        if (await db.Recommendations.AnyAsync(x => x.UserId == studentId && x.InputHash == hash && x.Status == RecommendationStatus.Active, cancellationToken))
        {
            await usage.LogCacheHitAsync(studentId, AiFeature.Recommendation, cancellationToken);
            return new RecommendationResult(RecommendationOutcome.Cached, "Оқу деректеріңіз өзгермеген — бұрынғы ұсыныстар әлі өзекті.");
        }

        var reservation = await usage.ReserveAsync(studentId, AiFeature.Recommendation, cancellationToken);
        var candidates = snapshot.Candidates.ToDictionary(x => x.ResourceId);
        AiExecution<RecommendationOutput> result;
        try
        {
            result = await executor.ExecuteAsync(reservation, AiPromptBuilder.Build(Prompt, AiFeature.Recommendation, context.Json),
                content => AiResponseValidator.ValidateRecommendations(AiResponseValidator.Parse<RecommendationOutput>(content),
                    candidates.ToDictionary(x => x.Key, x => x.Value.Completed)), cancellationToken);
        }
        catch (AiProviderException ex)
        {
            return new RecommendationResult(RecommendationOutcome.Failed, ex.Message);
        }

        var now = clock.UtcNow;
        var batch = Guid.NewGuid().ToString("N");
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Тарих жойылмайды: бұрынғы белсенді ұсыныстар Expired.
        await db.Recommendations.Where(x => x.UserId == studentId && (x.Status == RecommendationStatus.Active || x.Status == RecommendationStatus.Opened))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, RecommendationStatus.Expired), cancellationToken);
        foreach (var item in result.Value.Recommendations)
        {
            var candidate = candidates[item.ResourceId];
            db.Recommendations.Add(new Recommendation
            {
                UserId = studentId, ResourceId = candidate.ResourceId, CourseId = candidate.CourseId, Type = RecommendationType,
                Content = item.Reason, LearningGoal = item.LearningGoal, BatchSummary = result.Value.Summary,
                Priority = item.Priority switch { "high" => RecommendationPriority.High, "low" => RecommendationPriority.Low, _ => RecommendationPriority.Medium },
                Purpose = candidate.Completed ? RecommendationPurpose.Review : RecommendationPurpose.NewLesson,
                Status = RecommendationStatus.Active, Provider = executor.ProviderName, Model = result.Model, PromptVersion = Prompt.Version,
                InputHash = hash, BatchId = batch, ExpiresAt = now.AddHours(options.Value.RecommendationTtlHours)
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new RecommendationResult(RecommendationOutcome.Generated, null, result.Value.Recommendations.Count);
    }

    public async Task<int?> OpenAsync(string studentId, int recommendationId, CancellationToken cancellationToken = default)
    {
        await RefreshStatusesAsync(studentId, cancellationToken);
        var rec = await db.Recommendations.SingleOrDefaultAsync(x => x.Id == recommendationId && x.UserId == studentId, cancellationToken);
        if (rec?.ResourceId is null || rec.Status is RecommendationStatus.Expired or RecommendationStatus.Dismissed) return null;
        if (rec.Status == RecommendationStatus.Active)
        {
            rec.Status = RecommendationStatus.Opened;
            rec.OpenedAt = clock.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        return rec.ResourceId;
    }

    public async Task<bool> DismissAsync(string studentId, int recommendationId, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        return await db.Recommendations.Where(x => x.Id == recommendationId && x.UserId == studentId
                                                   && (x.Status == RecommendationStatus.Active || x.Status == RecommendationStatus.Opened))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, RecommendationStatus.Dismissed).SetProperty(x => x.IsDismissed, true)
                .SetProperty(x => x.DismissedAt, now), cancellationToken) > 0;
    }

    /// <summary>
    /// Ескірген (TTL), қолжетімсіз (архивтелген/жарияланбаған материал, тіркелу жоқ) ұсыныстар Expired;
    /// жаңа сабақ ұсынысы студент оны аяқтаса — Completed. Тек ағымдағы студенттің жазбалары.
    /// </summary>
    private async Task RefreshStatusesAsync(string studentId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var open = db.Recommendations.Where(x => x.UserId == studentId && (x.Status == RecommendationStatus.Active || x.Status == RecommendationStatus.Opened));
        await open.Where(x => x.ResourceId == null || (x.ExpiresAt != null && x.ExpiresAt < now)
                              || x.Resource!.Status != PublicationStatus.Published || x.Resource.Topic.Status != PublicationStatus.Published
                              || x.Resource.Topic.Course.Status != PublicationStatus.Published
                              || !x.Resource.Topic.Course.Enrollments.Any(e => e.StudentId == studentId))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, RecommendationStatus.Expired), cancellationToken);
        await open.Where(x => x.Purpose == RecommendationPurpose.NewLesson && x.Resource!.ProgressRecords.Any(p => p.StudentId == studentId))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, RecommendationStatus.Completed).SetProperty(x => x.CompletedAt, now), cancellationToken);
    }

    public static IReadOnlyList<SystemRecommendation> SystemRecommendations(LearningSnapshot snapshot) =>
        snapshot.Candidates.Take(3).Select(c => new SystemRecommendation(c.ResourceId, c.Title, c.TopicTitle, c.CourseTitle, c.Completed,
            c.InWeakTopic ? (c.Completed ? "Әлсіз тақырыпты қайталау" : "Әлсіз тақырыптағы аяқталмаған сабақ") : "Курстағы келесі аяқталмаған сабақ")).ToList();
}
