using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Services.Interfaces;

namespace Qadam.Services.AI.Context;

public sealed record WeakTopic(int TopicId, string Title, int CourseId, string CourseTitle, decimal? AverageTestPercent, int WrongAnswers, int LowAssignments)
{
    /// <summary>Әлсіздік дәрежесі: көп болған сайын жоғары басымдық.</summary>
    public int Severity => WrongAnswers * 10 + LowAssignments * 15 + (AverageTestPercent is { } p ? (int)Math.Max(0, 100 - p) : 0);
}

public sealed record CandidateResource(int ResourceId, string Title, int TopicId, string TopicTitle, int CourseId, string CourseTitle,
    string Summary, bool Completed, bool InWeakTopic, int Score, int EstimatedMinutes)
{
    public bool IsReview => Completed;
}

public sealed record LearningSnapshot(IReadOnlyList<(int CourseId, string Title, decimal Progress)> Courses, IReadOnlyList<WeakTopic> WeakTopics,
    IReadOnlyList<CandidateResource> Candidates, int ActiveDaysLast14, int CompletedResources, int CompletedAttempts)
{
    public bool HasEnrollments => Courses.Count > 0;
    /// <summary>Жекелендірілген ұсыныс үшін нақты оқу деректері жеткілікті ме.</summary>
    public bool HasLearningData => CompletedResources > 0 || CompletedAttempts > 0;
}

/// <summary>
/// Детерминистік, AI-сыз оқу талдауы (Stage 1): әлсіз тақырыптар және студентке қолжетімді кандидат материалдар.
/// Кандидат — тек тіркелген, жарияланған курстағы жарияланған тақырыптың жарияланған материалы.
/// Аяқталған материал тек әлсіз тақырыпта (қайталау) кандидат болады. Бұл нәтиже AI жоқ кезде «Жүйелік ұсыным» ретінде де қолданылады.
/// </summary>
public interface ILearningInsightsService
{
    Task<LearningSnapshot> GetSnapshotAsync(string studentId, int candidateLimit, int? onlyCourseId = null, CancellationToken cancellationToken = default);
}

public sealed class LearningInsightsService(ApplicationDbContext db, IProgressService progress) : ILearningInsightsService
{
    public async Task<LearningSnapshot> GetSnapshotAsync(string studentId, int candidateLimit, int? onlyCourseId = null, CancellationToken cancellationToken = default)
    {
        var courses = await db.Enrollments.AsNoTracking()
            .Where(x => x.StudentId == studentId && x.Course.Status == PublicationStatus.Published && (onlyCourseId == null || x.CourseId == onlyCourseId))
            .OrderByDescending(x => x.EnrolledAt).Select(x => new { x.CourseId, x.Course.Title }).ToListAsync(cancellationToken);
        var courseIds = courses.Select(x => x.CourseId).ToList();
        var progressMap = courseIds.Count == 0 ? new Dictionary<int, decimal>() : await progress.GetCoursesProgressAsync(courseIds, studentId, cancellationToken);

        var weak = await WeakTopicsAsync(studentId, courseIds, cancellationToken);
        var weakIds = weak.Select(x => x.TopicId).ToHashSet();

        var resources = await db.Resources.AsNoTracking()
            .Where(x => courseIds.Contains(x.Topic.CourseId) && x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published)
            .OrderBy(x => x.Topic.CourseId).ThenBy(x => x.Topic.Order).ThenBy(x => x.Order)
            .Select(x => new
            {
                x.Id, x.Title, x.TopicId, TopicTitle = x.Topic.Title, x.Topic.CourseId, CourseTitle = x.Topic.Course.Title, x.IsRequired, x.Content,
                Completed = x.ProgressRecords.Any(p => p.StudentId == studentId)
            })
            .Take(2000).ToListAsync(cancellationToken);

        var candidates = new List<CandidateResource>();
        foreach (var group in resources.GroupBy(x => x.CourseId))
        {
            var nextRank = 0;
            foreach (var r in group)
            {
                var inWeak = weakIds.Contains(r.TopicId);
                if (r.Completed && !inWeak) continue; // аяқталған материал тек әлсіз тақырыпты қайталау үшін
                var score = 0;
                if (inWeak) score += r.Completed ? 40 : 60;
                if (!r.Completed)
                {
                    score += Math.Max(5, 35 - nextRank * 8) + (r.IsRequired ? 5 : 0);
                    nextRank++;
                }
                candidates.Add(new CandidateResource(r.Id, r.Title, r.TopicId, r.TopicTitle, r.CourseId, r.CourseTitle, Summarize(r.Content), r.Completed, inWeak, score, EstimateMinutes(r.Content)));
            }
        }

        var since = DateTime.UtcNow.AddDays(-14);
        var activeDays = await db.AnalyticsEvents.AsNoTracking().Where(x => x.UserId == studentId && x.OccurredAt >= since)
            .Select(x => x.OccurredAt.Date).Distinct().CountAsync(cancellationToken);
        return new LearningSnapshot(
            courses.Select(x => (x.CourseId, x.Title, progressMap.GetValueOrDefault(x.CourseId))).ToList(),
            weak,
            candidates.OrderByDescending(x => x.Score).ThenBy(x => x.CourseId).Take(candidateLimit).ToList(),
            activeDays,
            await db.ResourceProgress.CountAsync(x => x.StudentId == studentId && courseIds.Contains(x.Resource.Topic.CourseId), cancellationToken),
            await db.TestAttempts.CountAsync(x => x.StudentId == studentId && x.IsCompleted && courseIds.Contains(x.Test.CourseId), cancellationToken));
    }

    /// <summary>
    /// Әлсіз тақырып: тақырыпқа байланған тесттерде соңғы attempt өту шегінен төмен немесе қате жауаптар бар (тест &lt; 80%),
    /// не тақырыптағы тапсырманың қорытынды бағасы &lt; 60%.
    /// </summary>
    private async Task<IReadOnlyList<WeakTopic>> WeakTopicsAsync(string studentId, IReadOnlyCollection<int> courseIds, CancellationToken cancellationToken)
    {
        if (courseIds.Count == 0) return [];
        var attempts = await db.TestAttempts.AsNoTracking()
            .Where(x => x.StudentId == studentId && x.IsCompleted && x.Test.TopicId != null && courseIds.Contains(x.Test.CourseId) && x.Test.Topic!.Status == PublicationStatus.Published)
            .Select(x => new { x.Id, x.TestId, TopicId = x.Test.TopicId!.Value, x.Percentage, x.PassingPercentageSnapshot, x.SubmittedAt })
            .ToListAsync(cancellationToken);
        var latest = attempts.GroupBy(x => x.TestId).Select(g => g.OrderByDescending(x => x.SubmittedAt).First()).ToList();
        var latestIds = latest.Select(x => x.Id).ToList();
        var wrong = await db.AttemptAnswers.AsNoTracking().Where(x => latestIds.Contains(x.TestAttemptId) && !x.IsCorrect)
            .GroupBy(x => x.TestAttemptId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

        var graded = await db.Submissions.AsNoTracking()
            .Where(x => x.StudentId == studentId && x.Status == SubmissionStatus.Graded && x.Score != null && x.Assignment.TopicId != null && courseIds.Contains(x.Assignment.CourseId))
            .Select(x => new { x.AssignmentId, TopicId = x.Assignment.TopicId!.Value, x.Score, x.Assignment.MaxScore, x.Revision })
            .ToListAsync(cancellationToken);
        var lowAssignments = graded.GroupBy(x => x.AssignmentId).Select(g => g.OrderByDescending(x => x.Revision).First())
            .Where(x => x.Score!.Value * 100 < x.MaxScore * 60).GroupBy(x => x.TopicId).ToDictionary(g => g.Key, g => g.Count());

        var topicStats = latest.GroupBy(x => x.TopicId).ToDictionary(g => g.Key, g => new
        {
            Average = Math.Round(g.Average(x => x.Percentage), 1),
            Wrong = g.Sum(x => wrong.GetValueOrDefault(x.Id)),
            Weak = g.Any(x => x.Percentage < x.PassingPercentageSnapshot || (x.Percentage < 80 && wrong.GetValueOrDefault(x.Id) > 0))
        });
        var weakTopicIds = topicStats.Where(x => x.Value.Weak).Select(x => x.Key).Union(lowAssignments.Keys).ToList();
        if (weakTopicIds.Count == 0) return [];
        var topics = await db.Topics.AsNoTracking().Where(x => weakTopicIds.Contains(x.Id) && x.Status == PublicationStatus.Published)
            .Select(x => new { x.Id, x.Title, x.CourseId, CourseTitle = x.Course.Title }).ToListAsync(cancellationToken);
        return topics.Select(t => new WeakTopic(t.Id, t.Title, t.CourseId, t.CourseTitle,
                topicStats.TryGetValue(t.Id, out var s) ? s.Average : null, s?.Wrong ?? 0, lowAssignments.GetValueOrDefault(t.Id)))
            .OrderByDescending(x => x.Severity).ToList();
    }

    /// <summary>Материалдың қысқа мазмұны (AI-ға шектеулі көлемде): код блоктарынсыз алғашқы ~220 таңба.</summary>
    internal static string Summarize(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return string.Empty;
        var text = string.Join(' ', Common.LessonContentParser.Parse(content)
            .Where(b => b.Kind is Common.LessonBlockKind.Paragraph or Common.LessonBlockKind.Heading).Select(b => b.Text));
        text = text.Replace('\n', ' ').Trim();
        return text.Length <= 220 ? text : text[..220] + "…";
    }

    /// <summary>Болжамды оқу уақыты: ~150 сөз/мин + код блогына 3 мин; 5–45 минут аралығында. Бұл өлшенген факт емес.</summary>
    internal static int EstimateMinutes(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return 5;
        var words = content.Split((char[])[' ', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Length;
        var codeBlocks = content.Split("```").Length / 2;
        return Math.Clamp((int)Math.Ceiling(words / 150.0) + codeBlocks * 3, 5, 45);
    }
}
