using Qadam.Models.Common;

namespace Qadam.Services.Analytics;

/// <summary>
/// Барлық есептің ортақ сүзгісі (query string-те сақталады). Күндер конфигурацияланған уақыт белдеуіндегі күнтізбелік күн;
/// қай уақыт белгісі сүзілетіні әр есепте көрсетілген (docs/analytics.md).
/// </summary>
public sealed class ReportFilter
{
    public int? CourseId { get; set; }
    public string? StudentId { get; set; }
    public int? TestId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;

    /// <summary>Сүзгіні қалыпқа келтіру кезінде жиналған ескертулер (query string-тен байланыстырылмайды).</summary>
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public List<string> Warnings { get; } = [];

    /// <summary>Жарамсыз мәндерді қауіпсіз әдепкіге келтіреді; ескертулерді қайтарады.</summary>
    public IReadOnlyList<string> Normalize(IReadOnlyCollection<string> allowedStatuses, IReadOnlyCollection<string> allowedSorts)
    {
        var warnings = Warnings;
        if (Page < 1 || Page > 100000) Page = 1;
        Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
        if (Search is { Length: > 100 }) Search = Search[..100];
        StudentId = string.IsNullOrWhiteSpace(StudentId) || StudentId.Length > 450 ? null : StudentId.Trim();
        if (CourseId is <= 0) CourseId = null;
        if (TestId is <= 0) TestId = null;
        if (Status is not null && !allowedStatuses.Contains(Status, StringComparer.OrdinalIgnoreCase))
        {
            warnings.Add("Белгісіз статус сүзгісі еленбеді.");
            Status = null;
        }
        Status = Status?.ToLowerInvariant();
        if (Sort is not null && !allowedSorts.Contains(Sort, StringComparer.OrdinalIgnoreCase)) Sort = null;
        Sort = Sort?.ToLowerInvariant();
        if (From is not null && To is not null && From > To)
        {
            warnings.Add("Басталу күні аяқталу күнінен кейін тұр — күн сүзгісі еленбеді.");
            From = To = null;
        }
        if (warnings.Count > 1) { var distinct = warnings.Distinct().ToList(); warnings.Clear(); warnings.AddRange(distinct); }
        return warnings;
    }

    public bool HasAny => CourseId is not null || StudentId is not null || TestId is not null || From is not null || To is not null
                          || Status is not null || Search is not null || Sort is not null;

    /// <summary>Сілтемелер мен CSV export үшін ағымдағы сүзгілер (бос мәндерсіз).</summary>
    public Dictionary<string, string> ToRouteValues(int? page = null)
    {
        var values = new Dictionary<string, string>();
        if (CourseId is not null) values["CourseId"] = CourseId.Value.ToString();
        if (StudentId is not null) values["StudentId"] = StudentId;
        if (TestId is not null) values["TestId"] = TestId.Value.ToString();
        if (From is not null) values["From"] = From.Value.ToString("yyyy-MM-dd");
        if (To is not null) values["To"] = To.Value.ToString("yyyy-MM-dd");
        if (Status is not null) values["Status"] = Status;
        if (Search is not null) values["Search"] = Search;
        if (Sort is not null) values["Sort"] = Sort;
        if ((page ?? Page) > 1) values["Page"] = (page ?? Page).ToString();
        return values;
    }
}

public sealed record ReportOption(string Value, string Label);

/// <summary>Есеп беттерінің ортақ контексті: оқытушының өз курстары, студенттері, тесттері (сүзгі тізімдері).</summary>
public sealed record ReportScope(
    IReadOnlyList<ReportOption> Courses,
    IReadOnlyList<ReportOption> Students,
    IReadOnlyList<ReportOption> Tests,
    IReadOnlyList<int> CourseIds,
    IReadOnlyList<string> Warnings);

public sealed record Paged<T>(IReadOnlyList<T> Items, int Total, int Page, int PageCount)
{
    public const int PageSize = 25;

    public static Paged<T> From(IReadOnlyList<T> all, int page)
    {
        var count = Math.Max(1, (int)Math.Ceiling(all.Count / (double)PageSize));
        var current = Math.Clamp(page, 1, count);
        return new Paged<T>(all.Skip((current - 1) * PageSize).Take(PageSize).ToList(), all.Count, current, count);
    }
}

public sealed record ChartSeries(string Label, IReadOnlyList<double> Values);

/// <summary>Chart.js-ке JSON ретінде берілетін нақты деректер (жалған мән жоқ). Кестелік балама бетте көрсетіледі.</summary>
public sealed record ChartData(string Type, IReadOnlyList<string> Labels, IReadOnlyList<ChartSeries> Series, string Title);

// ---------- 1. Курс прогресі ----------
public static class ProgressStatus
{
    public const string NotStarted = "notstarted";
    public const string InProgress = "inprogress";
    public const string Completed = "completed";
    public static readonly string[] All = [NotStarted, InProgress, Completed];

    public static string ToDisplay(string status) => status switch
    {
        NotStarted => "Басталмаған",
        InProgress => "Оқуда",
        Completed => "Аяқталған",
        _ => status
    };
}

public sealed record ProgressRow(
    string StudentId, string StudentName, int CourseId, string CourseTitle, DateTime EnrolledAt,
    int Done, int Required, double Percent, string Status, DateTime? CompletedAt, DateTime? LastActivityAt);

public sealed record CourseProgressReport(
    Paged<ProgressRow> Rows, IReadOnlyList<ProgressRow> All, int Enrollments, int DistinctStudents,
    double? AverageProgress, double? CompletionRate, ChartData Distribution);

// ---------- 2. Тест нәтижелері ----------
public sealed record AttemptRow(
    int AttemptId, string StudentId, string StudentName, int CourseId, string CourseTitle, int TestId, string TestTitle,
    DateTime SubmittedAt, int Earned, int Maximum, double Percent, bool Passed, int PassingPercent);

public sealed record TestSummaryRow(int TestId, string Title, string CourseTitle, int Attempts, int Students, double? AverageScore, double? PassRate, int StudentsPassed);

public sealed record QuestionErrorRow(int QuestionId, string Text, int Answers, int Wrong, double? ErrorRate);

public sealed record TestResultsReport(
    Paged<AttemptRow> Rows, IReadOnlyList<AttemptRow> All, IReadOnlyList<TestSummaryRow> Tests, IReadOnlyList<QuestionErrorRow> QuestionErrors,
    int Attempts, int Students, double? AverageScore, double? PassRate, ChartData ScoreDistribution);

// ---------- 3. Студент белсенділігі ----------
public sealed record ActivityRow(
    string StudentId, string StudentName, int Actions, int Materials, int Tests, int Assignments, int ActiveDays, DateTime? LastActivityAt)
{
    public bool IsActive => Actions > 0;
}

public sealed record HeatmapCell(DateOnly Date, int Actions, int Level);

public sealed record StudentActivityReport(
    Paged<ActivityRow> Rows, IReadOnlyList<ActivityRow> All, DateOnly From, DateOnly To,
    int EnrolledStudents, int ActiveStudents, double? ActiveRate, int TotalActions,
    ChartData Trend, IReadOnlyList<IReadOnlyList<HeatmapCell?>> Heatmap, string TimeZone);

// ---------- 4. XP және жетістіктер ----------
public sealed record XpStudentRow(
    string StudentId, string StudentName, int CourseXp, int MaterialsXp, int TestsXp, int AssignmentsXp, int CourseCompletionXp, int Events, DateTime? LastXpAt);

public sealed record AchievementDistributionRow(string Code, string Title, string Category, string IconKey, int Students);

public sealed record XpAchievementsReport(
    Paged<XpStudentRow> Rows, IReadOnlyList<XpStudentRow> All, int TotalCourseXp, int StudentsWithXp, int EnrolledStudents,
    double? AverageXpPerStudent, ChartData ByRule, IReadOnlyList<AchievementDistributionRow> Achievements, int StudentsWithAchievements);

// ---------- 5. Оқытушы жиынтығы ----------
public sealed record CourseSummaryRow(
    int CourseId, string Title, PublicationStatus Status, int Enrolled, int ActiveStudents, double? AverageProgress,
    double? CompletionRate, int Attempts, double? PassRate, double? AverageScore, int PendingSubmissions, int GradedSubmissions, int CourseXp);

public sealed record TeacherSummaryReport(
    IReadOnlyList<CourseSummaryRow> Courses, CourseSummaryRow Total, DateOnly From, DateOnly To, ChartData Trend);
