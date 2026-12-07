using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Options;
using Qadam.Services.AI.Prompts;
using Qadam.Services.AI.Providers;
using Qadam.Services.Common;

namespace Qadam.Services.AI.Context;

// AI-ға жіберілетін контекст: тек оқу деректері. Email, аты-жөні, UserId, IP, cookie және басқа студенттердің деректері ЖОҚ.
public sealed record AnalysisQuestion(int QuestionId, string Question, IReadOnlyList<string> Options, string? StudentAnswer, string CorrectAnswer, string? TeacherExplanation);
public sealed record AnalysisMaterial(int ResourceId, string Title, string Topic, string Summary);
public sealed record ErrorAnalysisContext(string Course, string? Topic, string Test, int Score, int MaxScore, decimal Percentage, bool Passed, int PassingPercentage,
    int TotalQuestions, IReadOnlyList<AnalysisQuestion> IncorrectQuestions, int OmittedIncorrectQuestions, IReadOnlyList<AnalysisMaterial> Materials);

public sealed record RecommendationCandidateDto(int ResourceId, string Title, string Topic, string Course, string Summary, bool Completed, bool WeakTopic);
public sealed record RecommendationContext(IReadOnlyList<object> Courses, IReadOnlyList<object> WeakTopics, int ActiveDaysLast14, IReadOnlyList<RecommendationCandidateDto> Candidates);

public sealed record StudyPlanCandidateDto(int ResourceId, string Title, string Topic, bool Completed, bool WeakTopic, int EstimatedMinutes);
public sealed record StudyPlanContext(string Course, decimal ProgressPercent, int MinutesPerDay, IReadOnlyList<string> WeakTopics, IReadOnlyList<StudyPlanCandidateDto> Candidates);

/// <summary>Контекст + оның тұрақты хэші (кэш кілті) + provider-ге баратын user хабарламасы.</summary>
public sealed record BuiltContext<T>(T Data, string Json, string Hash);

/// <summary>
/// DB → AI контексті. Тек read-only сұраныстар; иелік пен жариялану күйі осында тексеріледі.
/// Көлем шегі: <see cref="AiOptions.MaxInputCharacters"/> (материал үзінділері алдымен қысқартылады).
/// </summary>
public sealed class AiContextBuilder(ApplicationDbContext db, ILearningInsightsService insights, IOptions<AiOptions> options)
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        WriteIndented = false
    };

    /// <summary>Attempt тек иесі және аяқталған болса. Әйтпесе null.</summary>
    public async Task<(TestAttempt Attempt, BuiltContext<ErrorAnalysisContext> Context)?> BuildErrorAnalysisAsync(string studentId, Guid attemptId, CancellationToken cancellationToken = default)
    {
        var attempt = await db.TestAttempts.AsNoTracking()
            .Include(x => x.Test).ThenInclude(x => x.Course)
            .Include(x => x.Test).ThenInclude(x => x.Topic)
            .Include(x => x.Answers)
            .SingleOrDefaultAsync(x => x.PublicId == attemptId && x.StudentId == studentId && x.IsCompleted, cancellationToken);
        if (attempt is null) return null;

        var snapshot = AttemptSnapshotSerializer.Deserialize(attempt.QuestionsSnapshotJson).ToDictionary(x => x.QuestionId);
        var incorrect = attempt.Answers.Where(x => !x.IsCorrect)
            .OrderBy(x => snapshot.TryGetValue(x.QuestionId, out var q) ? q.Order : int.MaxValue).ThenBy(x => x.Id)
            .Select(a =>
            {
                // Дұрыс жауап тек attempt snapshot-ынан (тест кейін өзгерсе де тарихи мән).
                snapshot.TryGetValue(a.QuestionId, out var q);
                return new AnalysisQuestion(a.QuestionId, Trim(a.QuestionSnapshot, 1500),
                    q?.Options.OrderBy(o => o.Order).Select(o => Trim(o.Text, 300)).ToList() ?? [],
                    a.SelectedAnswerSnapshot is null ? null : Trim(a.SelectedAnswerSnapshot, 500), Trim(a.CorrectAnswerSnapshot, 500),
                    string.IsNullOrWhiteSpace(a.ExplanationSnapshot) ? null : Trim(a.ExplanationSnapshot, 800));
            }).ToList();
        var limit = options.Value.MaxQuestionsPerAnalysis;

        var materials = await db.Resources.AsNoTracking()
            .Where(x => x.Topic.CourseId == attempt.Test.CourseId && x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published
                        && x.Topic.Course.Status == PublicationStatus.Published)
            .OrderBy(x => x.TopicId == attempt.Test.TopicId ? 0 : 1).ThenBy(x => x.Topic.Order).ThenBy(x => x.Order)
            .Select(x => new { x.Id, x.Title, Topic = x.Topic.Title, x.Content }).Take(8).ToListAsync(cancellationToken);

        var data = new ErrorAnalysisContext(attempt.Test.Course.Title, attempt.Test.Topic?.Title, attempt.TestTitleSnapshot,
            attempt.EarnedPoints, attempt.MaximumPoints, attempt.Percentage, attempt.Passed, attempt.PassingPercentageSnapshot,
            attempt.Answers.Count, incorrect.Take(limit).ToList(), Math.Max(0, incorrect.Count - limit),
            materials.Select(m => new AnalysisMaterial(m.Id, m.Title, m.Topic, LearningInsightsService.Summarize(m.Content))).ToList());
        data = FitErrorAnalysis(data);
        return (attempt, Build(data));
    }

    public async Task<(LearningSnapshot Snapshot, BuiltContext<RecommendationContext> Context)> BuildRecommendationAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var snapshot = await insights.GetSnapshotAsync(studentId, options.Value.RecommendationCandidates, cancellationToken: cancellationToken);
        var data = new RecommendationContext(
            snapshot.Courses.Select(c => (object)new { course = c.Title, progressPercent = c.Progress }).ToList(),
            snapshot.WeakTopics.Take(6).Select(t => (object)new { topic = t.Title, course = t.CourseTitle, averageTestPercent = t.AverageTestPercent, wrongAnswers = t.WrongAnswers, lowAssignmentGrades = t.LowAssignments }).ToList(),
            snapshot.ActiveDaysLast14,
            snapshot.Candidates.Select(c => new RecommendationCandidateDto(c.ResourceId, c.Title, c.TopicTitle, c.CourseTitle, c.Summary, c.Completed, c.InWeakTopic)).ToList());
        return (snapshot, Build(data));
    }

    public async Task<(LearningSnapshot Snapshot, BuiltContext<StudyPlanContext> Context)?> BuildStudyPlanAsync(string studentId, int courseId, int minutesPerDay, CancellationToken cancellationToken = default)
    {
        var snapshot = await insights.GetSnapshotAsync(studentId, 25, courseId, cancellationToken);
        if (!snapshot.HasEnrollments) return null;
        var course = snapshot.Courses[0];
        // Жоспар курс ретімен: кандидаттарды курс ішіндегі ретке қайтару.
        var order = await db.Resources.AsNoTracking().Where(x => x.Topic.CourseId == courseId)
            .Select(x => new { x.Id, x.Topic.Order, ResourceOrder = x.Order }).ToDictionaryAsync(x => x.Id, x => x.Order * 1000 + x.ResourceOrder, cancellationToken);
        var data = new StudyPlanContext(course.Title, course.Progress, minutesPerDay,
            snapshot.WeakTopics.Select(t => t.Title).Take(6).ToList(),
            snapshot.Candidates.OrderBy(c => order.GetValueOrDefault(c.ResourceId))
                .Select(c => new StudyPlanCandidateDto(c.ResourceId, c.Title, c.TopicTitle, c.Completed, c.InWeakTopic, c.EstimatedMinutes)).ToList());
        return (snapshot, Build(data));
    }

    /// <summary>Tutor контексті: тек курс атаулары мен прогресс (жеке деректерсіз, тест сұрақтарынсыз).</summary>
    public async Task<string> BuildTutorContextAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var snapshot = await insights.GetSnapshotAsync(studentId, 0, cancellationToken: cancellationToken);
        var data = new
        {
            courses = snapshot.Courses.Select(c => new { course = c.Title, progressPercent = c.Progress }),
            weakTopics = snapshot.WeakTopics.Take(4).Select(t => t.Title)
        };
        return JsonSerializer.Serialize(data, Json);
    }

    public static string Hash(params string?[] parts)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\u001f", parts.Select(p => p ?? string.Empty))));
        return Convert.ToHexStringLower(bytes);
    }

    private BuiltContext<T> Build<T>(T data)
    {
        var json = JsonSerializer.Serialize(data, Json);
        return new BuiltContext<T>(data, json, Hash(json));
    }

    /// <summary>Көлем шегі: алдымен материал үзінділері, содан кейін түсіндірмелер қысқартылады; сұрақтар жасырылмайды (OmittedIncorrectQuestions).</summary>
    private ErrorAnalysisContext FitErrorAnalysis(ErrorAnalysisContext data)
    {
        var max = options.Value.MaxInputCharacters;
        if (JsonSerializer.Serialize(data, Json).Length <= max) return data;
        data = data with { Materials = data.Materials.Select(m => m with { Summary = Trim(m.Summary, 80) }).ToList() };
        if (JsonSerializer.Serialize(data, Json).Length <= max) return data;
        data = data with { IncorrectQuestions = data.IncorrectQuestions.Select(q => q with { Question = Trim(q.Question, 500), TeacherExplanation = q.TeacherExplanation is null ? null : Trim(q.TeacherExplanation, 200), Options = q.Options.Select(o => Trim(o, 120)).ToList() }).ToList() };
        while (JsonSerializer.Serialize(data, Json).Length > max && data.IncorrectQuestions.Count > 1)
            data = data with { IncorrectQuestions = data.IncorrectQuestions.Take(data.IncorrectQuestions.Count - 1).ToList(), OmittedIncorrectQuestions = data.OmittedIncorrectQuestions + 1 };
        return data;
    }

    internal static string Trim(string value, int max) => value.Length <= max ? value : value[..max] + "…";

}
