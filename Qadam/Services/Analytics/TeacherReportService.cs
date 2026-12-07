using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Services.Gamification;

namespace Qadam.Services.Analytics;

/// <summary>
/// Оқытушы есептері. Әр сұраныс алдымен оқытушының өз курстарына (Course.TeacherId == teacherId) шектеледі;
/// бөтен курс сүзгісі <see cref="ReportScopeException"/> тудырады (контроллер 404 қайтарады).
/// Студент белсенділігіне тек студенттің өз әрекеттері кіреді (оқытушының бағалауы кірмейді).
/// Сұраныстар шектелген (MaxScan) — шексіз жүктеу жоқ.
/// </summary>
public interface ITeacherReportService
{
    Task<ReportScope> GetScopeAsync(string teacherId, ReportFilter filter, IReadOnlyCollection<string> statuses, IReadOnlyCollection<string> sorts, CancellationToken cancellationToken = default);
    Task<CourseProgressReport> GetCourseProgressAsync(string teacherId, ReportFilter filter, CancellationToken cancellationToken = default);
    Task<TestResultsReport> GetTestResultsAsync(string teacherId, ReportFilter filter, CancellationToken cancellationToken = default);
    Task<StudentActivityReport> GetStudentActivityAsync(string teacherId, ReportFilter filter, CancellationToken cancellationToken = default);
    Task<XpAchievementsReport> GetXpAchievementsAsync(string teacherId, ReportFilter filter, CancellationToken cancellationToken = default);
    Task<TeacherSummaryReport> GetSummaryAsync(string teacherId, ReportFilter filter, CancellationToken cancellationToken = default);
}

/// <summary>Оқытушыға тиесілі емес курс/тест сүзгісі (бар-жоғы ашылмайды → 404).</summary>
public sealed class ReportScopeException() : Exception("Есеп аясы табылмады.");

public static class ReportSorts
{
    public static readonly string[] Progress = ["name", "course", "progress", "progress_asc", "activity", "enrolled"];
    public static readonly string[] Tests = ["date", "date_asc", "score", "score_asc", "name"];
    public static readonly string[] Activity = ["actions", "name", "activity", "days"];
    public static readonly string[] Xp = ["xp", "name", "events", "recent"];
    public static readonly string[] None = [];
    public static readonly string[] TestStatuses = ["passed", "failed"];
    public static readonly string[] ActivityStatuses = ["active", "inactive"];
}

public sealed class TeacherReportService(ApplicationDbContext db, LearningClock clock) : ITeacherReportService
{
    /// <summary>Бір сұраныста жүктелетін ең көп жол саны (шексіз сұраныстан қорғаныс).</summary>
    public const int MaxScan = 50000;
    public const int DefaultPeriodDays = 30;
    public const int MaxPeriodDays = 366;

    private sealed record Action(string StudentId, int CourseId, DateTime At, char Kind); // M — материал, T — тест, A — тапсырма

    public async Task<ReportScope> GetScopeAsync(string teacherId, ReportFilter filter, IReadOnlyCollection<string> statuses, IReadOnlyCollection<string> sorts, CancellationToken cancellationToken = default)
    {
        var warnings = filter.Normalize(statuses, sorts);
        var courses = await db.Courses.AsNoTracking().Where(x => x.TeacherId == teacherId)
            .OrderBy(x => x.Title).Select(x => new { x.Id, x.Title }).ToListAsync(cancellationToken);
        if (filter.CourseId is not null && courses.All(x => x.Id != filter.CourseId)) throw new ReportScopeException();
        var courseIds = filter.CourseId is null ? courses.Select(x => x.Id).ToList() : [filter.CourseId.Value];

        var students = await db.Enrollments.AsNoTracking().Where(x => courseIds.Contains(x.CourseId))
            .Select(x => new { x.StudentId, x.Student.FullName }).Distinct().Take(MaxScan).ToListAsync(cancellationToken);
        var tests = await db.Tests.AsNoTracking().Where(x => courseIds.Contains(x.CourseId))
            .OrderBy(x => x.Title).Select(x => new { x.Id, x.Title }).ToListAsync(cancellationToken);
        if (filter.TestId is not null && tests.All(x => x.Id != filter.TestId)) throw new ReportScopeException();
        if (filter.StudentId is not null && students.All(x => x.StudentId != filter.StudentId))
        {
            filter.Warnings.Add("Таңдалған студент бұл курстарға тіркелмеген.");
            filter.StudentId = null;
        }

        return new ReportScope(
            courses.Select(x => new ReportOption(x.Id.ToString(), x.Title)).ToList(),
            students.OrderBy(x => x.FullName).Select(x => new ReportOption(x.StudentId, x.FullName)).ToList(),
            tests.Select(x => new ReportOption(x.Id.ToString(), x.Title)).ToList(),
            courseIds,
            warnings.Distinct().ToList());
    }

    // ---------------------------------------------------------------- 1. Курс прогресі
    public async Task<CourseProgressReport> GetCourseProgressAsync(string teacherId, ReportFilter filter, CancellationToken cancellationToken = default)
    {
        var scope = await GetScopeAsync(teacherId, filter, ProgressStatus.All, ReportSorts.Progress, cancellationToken);
        var rows = await LoadProgressRowsAsync(scope.CourseIds, cancellationToken);

        // Күн сүзгісі: Enrollment.EnrolledAt (тіркелген күн).
        var (fromUtc, toUtc) = Bounds(filter.From, filter.To);
        IEnumerable<ProgressRow> q = rows;
        if (filter.StudentId is not null) q = q.Where(x => x.StudentId == filter.StudentId);
        if (fromUtc is not null) q = q.Where(x => x.EnrolledAt >= fromUtc);
        if (toUtc is not null) q = q.Where(x => x.EnrolledAt < toUtc);
        if (filter.Search is not null) q = q.Where(x => Contains(x.StudentName, filter.Search) || Contains(x.CourseTitle, filter.Search));
        if (filter.Status is not null) q = q.Where(x => x.Status == filter.Status);
        q = filter.Sort switch
        {
            "course" => q.OrderBy(x => x.CourseTitle).ThenBy(x => x.StudentName),
            "progress" => q.OrderByDescending(x => x.Percent).ThenBy(x => x.StudentName),
            "progress_asc" => q.OrderBy(x => x.Percent).ThenBy(x => x.StudentName),
            "activity" => q.OrderByDescending(x => x.LastActivityAt ?? DateTime.MinValue).ThenBy(x => x.StudentName),
            "enrolled" => q.OrderByDescending(x => x.EnrolledAt).ThenBy(x => x.StudentName),
            _ => q.OrderBy(x => x.StudentName, StringComparer.CurrentCulture).ThenBy(x => x.CourseTitle)
        };
        var all = q.ToList();

        string[] buckets = ["0%", "1–25%", "26–50%", "51–75%", "76–99%", "100%"];
        var counts = new double[buckets.Length];
        foreach (var row in all)
            counts[row.Percent <= 0 ? 0 : row.Percent >= 100 ? 5 : row.Percent <= 25 ? 1 : row.Percent <= 50 ? 2 : row.Percent <= 75 ? 3 : 4]++;

        return new CourseProgressReport(
            Paged<ProgressRow>.From(all, filter.Page), all, all.Count, all.Select(x => x.StudentId).Distinct().Count(),
            ReportMetrics.Average(all.Select(x => x.Percent)),
            ReportMetrics.Rate(all.Count(x => x.Status == ProgressStatus.Completed), all.Count),
            new ChartData("bar", buckets, [new ChartSeries("Тіркелулер саны", counts)], "Прогресс бойынша тіркелулер"));
    }

    /// <summary>Әр тіркелу үшін Phase 01 формуласы бойынша прогресс (міндетті, жарияланған материалдар).</summary>
    private async Task<List<ProgressRow>> LoadProgressRowsAsync(IReadOnlyList<int> courseIds, CancellationToken cancellationToken)
    {
        var enrollments = await db.Enrollments.AsNoTracking().Where(x => courseIds.Contains(x.CourseId))
            .Select(x => new { x.StudentId, x.Student.FullName, x.CourseId, x.Course.Title, x.EnrolledAt })
            .Take(MaxScan).ToListAsync(cancellationToken);
        var required = await db.Resources.AsNoTracking()
            .Where(x => courseIds.Contains(x.Topic.CourseId) && x.IsRequired && x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published)
            .Select(x => new { x.Id, x.Topic.CourseId }).ToListAsync(cancellationToken);
        var requiredIds = required.Select(x => x.Id).ToHashSet();
        var requiredCount = required.GroupBy(x => x.CourseId).ToDictionary(g => g.Key, g => g.Count());

        var progress = await db.ResourceProgress.AsNoTracking().Where(x => courseIds.Contains(x.Resource.Topic.CourseId))
            .Select(x => new { x.StudentId, x.ResourceId, x.Resource.Topic.CourseId, x.CompletedAt })
            .Take(MaxScan).ToListAsync(cancellationToken);
        var done = progress.Where(x => requiredIds.Contains(x.ResourceId))
            .GroupBy(x => (x.StudentId, x.CourseId)).ToDictionary(g => g.Key, g => g.Count());
        var completions = await db.CourseCompletions.AsNoTracking().Where(x => courseIds.Contains(x.CourseId))
            .Select(x => new { x.StudentId, x.CourseId, x.CompletedAt }).ToListAsync(cancellationToken);
        var completedAt = completions.ToDictionary(x => (x.StudentId, x.CourseId), x => x.CompletedAt);
        var lastActivity = (await LoadActionsAsync(courseIds, null, null, cancellationToken))
            .GroupBy(x => (x.StudentId, x.CourseId)).ToDictionary(g => g.Key, g => g.Max(x => x.At));

        return enrollments.Select(e =>
        {
            var key = (e.StudentId, e.CourseId);
            var total = requiredCount.GetValueOrDefault(e.CourseId);
            var finished = done.GetValueOrDefault(key);
            var percent = total == 0 ? 0 : Math.Round(finished * 100.0 / total, 2);
            var completion = completedAt.TryGetValue(key, out var at) ? at : (DateTime?)null;
            // Аяқталу — тарихи CourseCompletion жазбасы (мазмұн кейін өзгерсе де сақталады).
            var status = completion is not null ? ProgressStatus.Completed : finished > 0 ? ProgressStatus.InProgress : ProgressStatus.NotStarted;
            return new ProgressRow(e.StudentId, e.FullName, e.CourseId, e.Title, e.EnrolledAt, finished, total, percent, status, completion,
                lastActivity.TryGetValue(key, out var last) ? last : null);
        }).ToList();
    }

    // ---------------------------------------------------------------- 2. Тест нәтижелері
    public async Task<TestResultsReport> GetTestResultsAsync(string teacherId, ReportFilter filter, CancellationToken cancellationToken = default)
    {
        var scope = await GetScopeAsync(teacherId, filter, ReportSorts.TestStatuses, ReportSorts.Tests, cancellationToken);
        // Күн сүзгісі: TestAttempt.SubmittedAt. Нәтижелер attempt snapshot-тарынан (тест кейін өзгерсе де).
        var (fromUtc, toUtc) = Bounds(filter.From, filter.To);
        var query = db.TestAttempts.AsNoTracking().Where(x => x.IsCompleted && x.SubmittedAt != null && scope.CourseIds.Contains(x.Test.CourseId));
        if (filter.TestId is not null) query = query.Where(x => x.TestId == filter.TestId);
        if (filter.StudentId is not null) query = query.Where(x => x.StudentId == filter.StudentId);
        if (fromUtc is not null) query = query.Where(x => x.SubmittedAt >= fromUtc);
        if (toUtc is not null) query = query.Where(x => x.SubmittedAt < toUtc);
        if (filter.Status == "passed") query = query.Where(x => x.Passed);
        if (filter.Status == "failed") query = query.Where(x => !x.Passed);
        var loaded = await query
            .Select(x => new AttemptRow(x.Id, x.StudentId, x.Student.FullName, x.Test.CourseId, x.Test.Course.Title, x.TestId, x.TestTitleSnapshot,
                x.SubmittedAt!.Value, x.EarnedPoints, x.MaximumPoints, 0, x.Passed, x.PassingPercentageSnapshot))
            .Take(MaxScan).ToListAsync(cancellationToken);
        IEnumerable<AttemptRow> q = loaded.Select(x => x with { Percent = ReportMetrics.ScorePercent(x.Earned, x.Maximum) });
        if (filter.Search is not null) q = q.Where(x => Contains(x.StudentName, filter.Search) || Contains(x.TestTitle, filter.Search));
        q = filter.Sort switch
        {
            "date_asc" => q.OrderBy(x => x.SubmittedAt),
            "score" => q.OrderByDescending(x => x.Percent).ThenByDescending(x => x.SubmittedAt),
            "score_asc" => q.OrderBy(x => x.Percent).ThenByDescending(x => x.SubmittedAt),
            "name" => q.OrderBy(x => x.StudentName, StringComparer.CurrentCulture).ThenByDescending(x => x.SubmittedAt),
            _ => q.OrderByDescending(x => x.SubmittedAt).ThenByDescending(x => x.AttemptId)
        };
        var all = q.ToList();

        var tests = all.GroupBy(x => x.TestId).Select(g => new TestSummaryRow(
                g.Key, g.OrderByDescending(x => x.SubmittedAt).First().TestTitle, g.First().CourseTitle, g.Count(), g.Select(x => x.StudentId).Distinct().Count(),
                ReportMetrics.Average(g.Select(x => x.Percent)), ReportMetrics.Rate(g.Count(x => x.Passed), g.Count()),
                g.Where(x => x.Passed).Select(x => x.StudentId).Distinct().Count()))
            .OrderBy(x => x.Title).ToList();

        // Сұрақ бойынша қате жиілігі: сүзілген attempt-тердің сақталған жауаптары (snapshot мәтінімен).
        var attemptIds = all.Select(x => x.AttemptId).ToList();
        var questionErrors = new List<QuestionErrorRow>();
        foreach (var chunk in attemptIds.Chunk(500))
        {
            var answers = await db.AttemptAnswers.AsNoTracking().Where(x => chunk.Contains(x.TestAttemptId))
                .Select(x => new { x.QuestionId, x.QuestionSnapshot, x.IsCorrect, x.TestAttemptId }).ToListAsync(cancellationToken);
            questionErrors.AddRange(answers.Select(x => new QuestionErrorRow(x.QuestionId, x.QuestionSnapshot, 1, x.IsCorrect ? 0 : 1, null)));
        }
        var errors = questionErrors.GroupBy(x => x.QuestionId)
            .Select(g => new QuestionErrorRow(g.Key, g.Last().Text, g.Count(), g.Sum(x => x.Wrong), ReportMetrics.Rate(g.Sum(x => x.Wrong), g.Count())))
            .OrderByDescending(x => x.ErrorRate).ThenByDescending(x => x.Wrong).Take(filter.TestId is null ? 10 : 100).ToList();

        string[] buckets = ["0–19%", "20–39%", "40–59%", "60–79%", "80–100%"];
        var counts = new double[buckets.Length];
        foreach (var row in all) counts[Math.Min(4, (int)(row.Percent / 20))]++;

        return new TestResultsReport(
            Paged<AttemptRow>.From(all, filter.Page), all, tests, errors, all.Count, all.Select(x => x.StudentId).Distinct().Count(),
            ReportMetrics.Average(all.Select(x => x.Percent)), ReportMetrics.Rate(all.Count(x => x.Passed), all.Count),
            new ChartData("bar", buckets, [new ChartSeries("Әрекеттер саны", counts)], "Балл бойынша бөлініс"));
    }

    // ---------------------------------------------------------------- 3. Студент белсенділігі
    public async Task<StudentActivityReport> GetStudentActivityAsync(string teacherId, ReportFilter filter, CancellationToken cancellationToken = default)
    {
        var scope = await GetScopeAsync(teacherId, filter, ReportSorts.ActivityStatuses, ReportSorts.Activity, cancellationToken);
        var (from, to) = Period(filter);
        var actions = await LoadActionsAsync(scope.CourseIds, clock.StartOfDayUtc(from), clock.StartOfDayUtc(to.AddDays(1)), cancellationToken);
        var students = await db.Enrollments.AsNoTracking().Where(x => scope.CourseIds.Contains(x.CourseId))
            .Select(x => new { x.StudentId, x.Student.FullName }).Distinct().Take(MaxScan).ToListAsync(cancellationToken);
        if (filter.StudentId is not null)
        {
            students = students.Where(x => x.StudentId == filter.StudentId).ToList();
            actions = actions.Where(x => x.StudentId == filter.StudentId).ToList();
        }
        var byStudent = actions.GroupBy(x => x.StudentId).ToDictionary(g => g.Key, g => g.ToList());

        IEnumerable<ActivityRow> q = students.Select(s =>
        {
            var list = byStudent.GetValueOrDefault(s.StudentId) ?? [];
            return new ActivityRow(s.StudentId, s.FullName, list.Count, list.Count(x => x.Kind == 'M'), list.Count(x => x.Kind == 'T'), list.Count(x => x.Kind == 'A'),
                list.Select(x => clock.ToLocalDate(x.At)).Distinct().Count(), list.Count == 0 ? null : list.Max(x => x.At));
        });
        var everyone = q.ToList();
        if (filter.Search is not null) q = everyone.Where(x => Contains(x.StudentName, filter.Search));
        else q = everyone;
        if (filter.Status == "active") q = q.Where(x => x.IsActive);
        if (filter.Status == "inactive") q = q.Where(x => !x.IsActive);
        q = filter.Sort switch
        {
            "name" => q.OrderBy(x => x.StudentName, StringComparer.CurrentCulture),
            "activity" => q.OrderByDescending(x => x.LastActivityAt ?? DateTime.MinValue).ThenBy(x => x.StudentName),
            "days" => q.OrderByDescending(x => x.ActiveDays).ThenBy(x => x.StudentName),
            _ => q.OrderByDescending(x => x.Actions).ThenBy(x => x.StudentName, StringComparer.CurrentCulture)
        };
        var all = q.ToList();

        var perDay = actions.GroupBy(x => clock.ToLocalDate(x.At)).ToDictionary(g => g.Key, g => g.ToList());
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays).ToList();
        var trend = new ChartData("line", days.Select(d => d.ToString("dd.MM")).ToList(),
            [
                new ChartSeries("Оқу әрекеттері", days.Select(d => (double)(perDay.GetValueOrDefault(d)?.Count ?? 0)).ToList()),
                new ChartSeries("Белсенді студенттер", days.Select(d => (double)(perDay.GetValueOrDefault(d)?.Select(x => x.StudentId).Distinct().Count() ?? 0)).ToList())
            ], "Күнделікті белсенділік");

        var active = everyone.Count(x => x.IsActive);
        return new StudentActivityReport(
            Paged<ActivityRow>.From(all, filter.Page), all, from, to, everyone.Count, active, ReportMetrics.Rate(active, everyone.Count), actions.Count,
            trend, BuildHeatmap(from, to, perDay.ToDictionary(x => x.Key, x => x.Value.Count)), clock.ZoneLabel);
    }

    /// <summary>Heatmap: бағандар — апталар (дүйсенбіден), жолдар — апта күндері. Деңгей 0..4 — кезеңдегі максимумға қатысты.</summary>
    public static IReadOnlyList<IReadOnlyList<HeatmapCell?>> BuildHeatmap(DateOnly from, DateOnly to, IReadOnlyDictionary<DateOnly, int> counts)
    {
        var start = from.AddDays(-(((int)from.DayOfWeek + 6) % 7));
        var max = counts.Count == 0 ? 0 : counts.Values.Max();
        var weeks = new List<IReadOnlyList<HeatmapCell?>>();
        for (var weekStart = start; weekStart <= to; weekStart = weekStart.AddDays(7))
        {
            var week = new List<HeatmapCell?>();
            for (var i = 0; i < 7; i++)
            {
                var day = weekStart.AddDays(i);
                if (day < from || day > to) { week.Add(null); continue; }
                var n = counts.GetValueOrDefault(day);
                var level = n == 0 || max == 0 ? 0 : Math.Clamp((int)Math.Ceiling(n * 4.0 / max), 1, 4);
                week.Add(new HeatmapCell(day, n, level));
            }
            weeks.Add(week);
        }
        return weeks;
    }

    /// <summary>Студенттің оқу әрекеттері (тек студент жасаған жазбалар): материал аяқтау, тест жіберу, тапсырма жіберу.</summary>
    private async Task<List<Action>> LoadActionsAsync(IReadOnlyList<int> courseIds, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        var progress = db.ResourceProgress.AsNoTracking().Where(x => courseIds.Contains(x.Resource.Topic.CourseId));
        var attempts = db.TestAttempts.AsNoTracking().Where(x => x.IsCompleted && x.SubmittedAt != null && courseIds.Contains(x.Test.CourseId));
        var submissions = db.Submissions.AsNoTracking().Where(x => courseIds.Contains(x.Assignment.CourseId));
        if (fromUtc is not null)
        {
            progress = progress.Where(x => x.CompletedAt >= fromUtc);
            attempts = attempts.Where(x => x.SubmittedAt >= fromUtc);
            submissions = submissions.Where(x => x.SubmittedAt >= fromUtc);
        }
        if (toUtc is not null)
        {
            progress = progress.Where(x => x.CompletedAt < toUtc);
            attempts = attempts.Where(x => x.SubmittedAt < toUtc);
            submissions = submissions.Where(x => x.SubmittedAt < toUtc);
        }
        var result = new List<Action>();
        result.AddRange((await progress.Select(x => new { x.StudentId, x.Resource.Topic.CourseId, x.CompletedAt }).Take(MaxScan).ToListAsync(cancellationToken))
            .Select(x => new Action(x.StudentId, x.CourseId, x.CompletedAt, 'M')));
        result.AddRange((await attempts.Select(x => new { x.StudentId, x.Test.CourseId, At = x.SubmittedAt!.Value }).Take(MaxScan).ToListAsync(cancellationToken))
            .Select(x => new Action(x.StudentId, x.CourseId, x.At, 'T')));
        result.AddRange((await submissions.Select(x => new { x.StudentId, x.Assignment.CourseId, x.SubmittedAt }).Take(MaxScan).ToListAsync(cancellationToken))
            .Select(x => new Action(x.StudentId, x.CourseId, x.SubmittedAt, 'A')));
        return result;
    }

    // ---------------------------------------------------------------- 4. XP және жетістіктер
    public async Task<XpAchievementsReport> GetXpAchievementsAsync(string teacherId, ReportFilter filter, CancellationToken cancellationToken = default)
    {
        var scope = await GetScopeAsync(teacherId, filter, ReportSorts.None, ReportSorts.Xp, cancellationToken);
        // Тек курсқа байланған XP (XpEvent.CourseId оқытушының курсы). Күн сүзгісі: XpEvent.OccurredAt.
        var (fromUtc, toUtc) = Bounds(filter.From, filter.To);
        var query = db.XpEvents.AsNoTracking().Where(x => x.CourseId != null && scope.CourseIds.Contains(x.CourseId.Value));
        if (filter.StudentId is not null) query = query.Where(x => x.UserId == filter.StudentId);
        if (fromUtc is not null) query = query.Where(x => x.OccurredAt >= fromUtc);
        if (toUtc is not null) query = query.Where(x => x.OccurredAt < toUtc);
        var events = await query.Select(x => new { x.UserId, x.RuleCode, x.Points, x.OccurredAt }).Take(MaxScan).ToListAsync(cancellationToken);

        var students = await db.Enrollments.AsNoTracking().Where(x => scope.CourseIds.Contains(x.CourseId))
            .Select(x => new { x.StudentId, x.Student.FullName }).Distinct().Take(MaxScan).ToListAsync(cancellationToken);
        if (filter.StudentId is not null) students = students.Where(x => x.StudentId == filter.StudentId).ToList();
        var names = students.ToDictionary(x => x.StudentId, x => x.FullName);

        IEnumerable<XpStudentRow> q = events.Where(x => names.ContainsKey(x.UserId)).GroupBy(x => x.UserId).Select(g => new XpStudentRow(
            g.Key, names[g.Key], g.Sum(x => x.Points),
            g.Where(x => x.RuleCode == XpRuleCodes.ResourceCompleted).Sum(x => x.Points),
            g.Where(x => x.RuleCode == XpRuleCodes.TestFirstPass).Sum(x => x.Points),
            g.Where(x => x.RuleCode == XpRuleCodes.AssignmentPassed).Sum(x => x.Points),
            g.Where(x => x.RuleCode == XpRuleCodes.CourseCompleted).Sum(x => x.Points),
            g.Count(), g.Max(x => x.OccurredAt)));
        if (filter.Search is not null) q = q.Where(x => Contains(x.StudentName, filter.Search));
        q = filter.Sort switch
        {
            "name" => q.OrderBy(x => x.StudentName, StringComparer.CurrentCulture),
            "events" => q.OrderByDescending(x => x.Events).ThenBy(x => x.StudentName),
            "recent" => q.OrderByDescending(x => x.LastXpAt).ThenBy(x => x.StudentName),
            _ => q.OrderByDescending(x => x.CourseXp).ThenBy(x => x.StudentName, StringComparer.CurrentCulture)
        };
        var all = q.ToList();
        var totalXp = all.Sum(x => x.CourseXp);

        var byRule = new ChartData("doughnut", XpRuleCodes.All.Select(XpRuleCodes.ToDisplay).ToList(),
            [new ChartSeries("XP", XpRuleCodes.All.Select(rule => (double)events.Where(x => x.RuleCode == rule && names.ContainsKey(x.UserId)).Sum(x => x.Points)).ToList())],
            "Курс XP-і ереже бойынша");

        // Жетістіктер жаһандық (курсқа байланбаған) — бөлек көрсетіледі, курс XP-імен араластырылмайды.
        var studentIds = students.Select(x => x.StudentId).ToList();
        var unlocked = new List<(int AchievementId, string UserId)>();
        foreach (var chunk in studentIds.Chunk(500))
            unlocked.AddRange((await db.UserAchievements.AsNoTracking().Where(x => chunk.Contains(x.UserId))
                .Select(x => new { x.AchievementId, x.UserId }).ToListAsync(cancellationToken)).Select(x => (x.AchievementId, x.UserId)));
        var definitions = await db.Achievements.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.SortOrder).ToListAsync(cancellationToken);
        var distribution = definitions.Select(a => new AchievementDistributionRow(a.Code, a.Name, a.Category, a.IconKey, unlocked.Count(x => x.AchievementId == a.Id))).ToList();

        return new XpAchievementsReport(
            Paged<XpStudentRow>.From(all, filter.Page), all, totalXp, all.Count, students.Count,
            students.Count == 0 ? null : Math.Round(totalXp / (double)students.Count, 1),
            byRule, distribution, unlocked.Select(x => x.UserId).Distinct().Count());
    }

    // ---------------------------------------------------------------- 5. Оқытушы жиынтығы
    public async Task<TeacherSummaryReport> GetSummaryAsync(string teacherId, ReportFilter filter, CancellationToken cancellationToken = default)
    {
        var scope = await GetScopeAsync(teacherId, filter, ReportSorts.None, ReportSorts.None, cancellationToken);
        var (from, to) = Period(filter);
        var fromUtc = clock.StartOfDayUtc(from);
        var toUtc = clock.StartOfDayUtc(to.AddDays(1));
        var courses = await db.Courses.AsNoTracking().Where(x => scope.CourseIds.Contains(x.Id))
            .OrderBy(x => x.Title).Select(x => new { x.Id, x.Title, x.Status }).ToListAsync(cancellationToken);

        // Прогресс/аяқтау — ағымдағы күй (кезеңге тәуелсіз); белсенділік, тест, XP — таңдалған кезеңде.
        var progress = await LoadProgressRowsAsync(scope.CourseIds, cancellationToken);
        var actions = await LoadActionsAsync(scope.CourseIds, fromUtc, toUtc, cancellationToken);
        var attempts = await db.TestAttempts.AsNoTracking()
            .Where(x => x.IsCompleted && x.SubmittedAt >= fromUtc && x.SubmittedAt < toUtc && scope.CourseIds.Contains(x.Test.CourseId))
            .Select(x => new { x.Test.CourseId, x.EarnedPoints, x.MaximumPoints, x.Passed }).Take(MaxScan).ToListAsync(cancellationToken);
        var submissions = await db.Submissions.AsNoTracking().Where(x => scope.CourseIds.Contains(x.Assignment.CourseId))
            .Select(x => new { x.Assignment.CourseId, x.Status }).Take(MaxScan).ToListAsync(cancellationToken);
        var xp = await db.XpEvents.AsNoTracking()
            .Where(x => x.CourseId != null && scope.CourseIds.Contains(x.CourseId.Value) && x.OccurredAt >= fromUtc && x.OccurredAt < toUtc)
            .GroupBy(x => x.CourseId!.Value).Select(g => new { CourseId = g.Key, Xp = g.Sum(x => x.Points) }).ToListAsync(cancellationToken);
        var enrolledIds = progress.Select(x => (x.StudentId, x.CourseId)).ToHashSet();

        CourseSummaryRow Build(int id, string title, PublicationStatus status, Func<int, bool> inScope)
        {
            var p = progress.Where(x => inScope(x.CourseId)).ToList();
            var a = attempts.Where(x => inScope(x.CourseId)).ToList();
            return new CourseSummaryRow(id, title, status,
                p.Select(x => x.StudentId).Distinct().Count(),
                actions.Where(x => inScope(x.CourseId) && enrolledIds.Contains((x.StudentId, x.CourseId))).Select(x => x.StudentId).Distinct().Count(),
                ReportMetrics.Average(p.Select(x => x.Percent)),
                ReportMetrics.Rate(p.Count(x => x.Status == ProgressStatus.Completed), p.Count),
                a.Count,
                ReportMetrics.Rate(a.Count(x => x.Passed), a.Count),
                ReportMetrics.Average(a.Select(x => ReportMetrics.ScorePercent(x.EarnedPoints, x.MaximumPoints))),
                submissions.Count(x => inScope(x.CourseId) && x.Status is SubmissionStatus.Submitted or SubmissionStatus.UnderReview),
                submissions.Count(x => inScope(x.CourseId) && x.Status == SubmissionStatus.Graded),
                xp.Where(x => inScope(x.CourseId)).Sum(x => x.Xp));
        }

        var rows = courses.Select(c => Build(c.Id, c.Title, c.Status, id => id == c.Id)).ToList();
        var ids = courses.Select(x => x.Id).ToHashSet();
        var total = Build(0, "Барлығы", PublicationStatus.Published, ids.Contains);

        var perDay = actions.GroupBy(x => clock.ToLocalDate(x.At)).ToDictionary(g => g.Key, g => g.Count());
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays).ToList();
        var trend = new ChartData("line", days.Select(d => d.ToString("dd.MM")).ToList(),
            [new ChartSeries("Оқу әрекеттері", days.Select(d => (double)perDay.GetValueOrDefault(d)).ToList())], "Күнделікті оқу әрекеттері");
        return new TeacherSummaryReport(rows, total, from, to, trend);
    }

    // ---------------------------------------------------------------- көмекшілер
    private (DateTime? FromUtc, DateTime? ToUtc) Bounds(DateOnly? from, DateOnly? to) =>
        (from is null ? null : clock.StartOfDayUtc(from.Value), to is null ? null : clock.StartOfDayUtc(to.Value.AddDays(1)));

    /// <summary>Кезең: әдепкі соңғы 30 күн (бүгінді қоса), ең ұзын — 366 күн.</summary>
    private (DateOnly From, DateOnly To) Period(ReportFilter filter)
    {
        var to = filter.To ?? clock.Today;
        var from = filter.From ?? to.AddDays(-(DefaultPeriodDays - 1));
        if (to.DayNumber - from.DayNumber + 1 > MaxPeriodDays) from = to.AddDays(-(MaxPeriodDays - 1));
        return (from, to);
    }

    private static bool Contains(string value, string search) => value.Contains(search, StringComparison.CurrentCultureIgnoreCase);
}
