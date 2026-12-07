using Microsoft.EntityFrameworkCore;
using Qadam.Data;

namespace Qadam.Services.Analytics;

public sealed record DifficultTopic(string Course, string Topic, int WrongAnswers, int TotalAnswers)
{
    public double? ErrorRate => ReportMetrics.Rate(WrongAnswers, TotalAnswers);
}

public sealed record DifficultQuestion(string Course, string Test, string Question, int WrongAnswers, int TotalAnswers)
{
    public double? ErrorRate => ReportMetrics.Rate(WrongAnswers, TotalAnswers);
}

public sealed record ErrorBucket(string Label, int Attempts);

public sealed record TeacherDifficulties(int Days, int Attempts, IReadOnlyList<DifficultTopic> Topics, IReadOnlyList<DifficultQuestion> Questions, IReadOnlyList<ErrorBucket> Distribution);

public interface ITeacherDifficultyService
{
    Task<TeacherDifficulties> GetAsync(string teacherId, int days = 90, CancellationToken cancellationToken = default);
}

/// <summary>
/// Оқытушының өз курстары бойынша оқу қиындықтары — тек DB агрегаттары (AI емес). Студенттердің жеке AI чаттары мен
/// AI талдауларының мазмұны мұнда қолданылмайды. Сұрақ мәтіні attempt snapshot-ынан.
/// </summary>
public sealed class TeacherDifficultyService(ApplicationDbContext db) : ITeacherDifficultyService
{
    public async Task<TeacherDifficulties> GetAsync(string teacherId, int days = 90, CancellationToken cancellationToken = default)
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var rows = await db.AttemptAnswers.AsNoTracking()
            .Where(x => x.TestAttempt.IsCompleted && x.TestAttempt.SubmittedAt >= since && x.TestAttempt.Test.Course.TeacherId == teacherId)
            .Select(x => new
            {
                x.TestAttemptId, x.QuestionId, x.QuestionSnapshot, x.IsCorrect,
                Test = x.TestAttempt.TestTitleSnapshot, Course = x.TestAttempt.Test.Course.Title,
                Topic = x.TestAttempt.Test.Topic != null ? x.TestAttempt.Test.Topic.Title : null
            })
            .Take(TeacherReportService.MaxScan).ToListAsync(cancellationToken);

        var topics = rows.Where(x => x.Topic != null).GroupBy(x => (x.Course, Topic: x.Topic!))
            .Select(g => new DifficultTopic(g.Key.Course, g.Key.Topic, g.Count(x => !x.IsCorrect), g.Count()))
            .Where(x => x.WrongAnswers > 0).OrderByDescending(x => x.ErrorRate).ThenByDescending(x => x.WrongAnswers).Take(5).ToList();
        var questions = rows.GroupBy(x => x.QuestionId)
            .Select(g => new DifficultQuestion(g.First().Course, g.First().Test, g.OrderByDescending(x => x.TestAttemptId).First().QuestionSnapshot,
                g.Count(x => !x.IsCorrect), g.Count()))
            .Where(x => x.WrongAnswers > 0).OrderByDescending(x => x.ErrorRate).ThenByDescending(x => x.WrongAnswers).Take(5).ToList();
        var perAttempt = rows.GroupBy(x => x.TestAttemptId).Select(g => g.Count(x => !x.IsCorrect)).ToList();
        var distribution = new List<ErrorBucket>
        {
            new("Қатесіз", perAttempt.Count(x => x == 0)),
            new("1 қате", perAttempt.Count(x => x == 1)),
            new("2 қате", perAttempt.Count(x => x == 2)),
            new("3+ қате", perAttempt.Count(x => x >= 3))
        };
        return new TeacherDifficulties(days, perAttempt.Count, topics, questions, distribution);
    }
}
