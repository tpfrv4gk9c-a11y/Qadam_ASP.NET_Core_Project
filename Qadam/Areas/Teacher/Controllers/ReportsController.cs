using Microsoft.AspNetCore.Mvc;
using Qadam.Data;
using Qadam.Services.Analytics;
using Qadam.Services.Gamification;
using Qadam.ViewModels.Teacher;

namespace Qadam.Areas.Teacher.Controllers;

/// <summary>
/// Оқытушы есептері. Логика <see cref="ITeacherReportService"/>-те; контроллер тек сүзгіні қабылдап, бетті немесе CSV қайтарады.
/// Барлық есеп тек ағымдағы оқытушының курстарына шектелген; бөтен курс/тест id → 404.
/// CSV ағымдағы сүзгілерді сақтайды (format=csv), ең көбі <see cref="CsvExport.MaxRows"/> жол.
/// </summary>
public sealed class ReportsController(ApplicationDbContext db, ITeacherReportService reports, LearningClock clock) : TeacherControllerBase(db)
{
    private static readonly (string, string)[] ProgressStatuses = ProgressStatus.All.Select(x => (x, ProgressStatus.ToDisplay(x))).ToArray();
    private static readonly (string, string)[] TestStatuses = [("passed", "Өтті"), ("failed", "Өтпеді")];
    private static readonly (string, string)[] ActivityStatuses = [("active", "Белсенді"), ("inactive", "Белсенді емес")];

    [HttpGet]
    public Task<IActionResult> Index([FromQuery] ReportFilter filter, string? format, CancellationToken cancellationToken) =>
        Run(filter, async () =>
        {
            var report = await reports.GetSummaryAsync(UserId, filter, cancellationToken);
            if (IsCsv(format))
                return Csv("summary", ["Курс", "Статус", "Тіркелген", "Белсенді", "Орташа прогресс %", "Аяқтау деңгейі %", "Тест әрекеттері", "Өту деңгейі %", "Орташа балл %", "Тексерілмеген", "Бағаланған", "Курс XP"],
                    report.Courses.Append(report.Total).Select(r => (IReadOnlyList<object?>)[r.Title, r.CourseId == 0 ? "" : r.Status.ToString(), r.Enrolled, r.ActiveStudents, r.AverageProgress, r.CompletionRate, r.Attempts, r.PassRate, r.AverageScore, r.PendingSubmissions, r.GradedSubmissions, r.CourseXp]));
            return View(await PageAsync(filter, report, nameof(Index), "Оқытушы жиынтығы", "Әр курс бойынша негізгі көрсеткіштер және жалпы қорытынды.",
                "Белсенділік, тест және XP — таңдалған кезеңде (әдепкі: соңғы 30 күн); прогресс пен аяқтау — ағымдағы күй.",
                ReportSorts.None, [], [], search: false, student: false, period: report, cancellationToken: cancellationToken));
        });

    [HttpGet]
    public Task<IActionResult> Progress([FromQuery] ReportFilter filter, string? format, CancellationToken cancellationToken) =>
        Run(filter, async () =>
        {
            var report = await reports.GetCourseProgressAsync(UserId, filter, cancellationToken);
            if (IsCsv(format))
                return Csv("course-progress", ["Студент", "Курс", "Тіркелген", "Аяқталған материал", "Міндетті материал", "Прогресс %", "Статус", "Аяқталған күні", "Соңғы белсенділік"],
                    report.All.Select(r => (IReadOnlyList<object?>)[r.StudentName, r.CourseTitle, r.EnrolledAt, r.Done, r.Required, r.Percent, ProgressStatus.ToDisplay(r.Status), r.CompletedAt, r.LastActivityAt]));
            return View(await PageAsync(filter, report, nameof(Progress), "Курс прогресі", "Әр студенттің курс бойынша прогресі (тек міндетті жарияланған материалдар).",
                "Күн сүзгісі: тіркелген күн (Enrollment.EnrolledAt).",
                ReportSorts.Progress, ProgressStatuses, [("name", "Аты бойынша"), ("course", "Курс бойынша"), ("progress", "Прогресс (жоғарыдан)"), ("progress_asc", "Прогресс (төменнен)"), ("activity", "Соңғы белсенділік"), ("enrolled", "Тіркелген күні")],
                cancellationToken: cancellationToken));
        });

    [HttpGet]
    public Task<IActionResult> Tests([FromQuery] ReportFilter filter, string? format, CancellationToken cancellationToken) =>
        Run(filter, async () =>
        {
            var report = await reports.GetTestResultsAsync(UserId, filter, cancellationToken);
            if (IsCsv(format))
                return Csv("test-results", ["Студент", "Курс", "Тест", "Жіберілген уақыты (UTC)", "Ұпай", "Максимум", "Нәтиже %", "Өту шегі %", "Өтті"],
                    report.All.Select(r => (IReadOnlyList<object?>)[r.StudentName, r.CourseTitle, r.TestTitle, r.SubmittedAt, r.Earned, r.Maximum, r.Percent, r.PassingPercent, r.Passed]));
            return View(await PageAsync(filter, report, nameof(Tests), "Тест нәтижелері", "Аяқталған әрекеттер тапсыру кезінде сақталған нұсқа бойынша (тест кейін өзгерсе де нәтиже өзгермейді).",
                "Күн сүзгісі: тестті жіберген уақыт (TestAttempt.SubmittedAt).",
                ReportSorts.Tests, TestStatuses, [("date", "Жаңалары алдымен"), ("date_asc", "Ескілері алдымен"), ("score", "Балл (жоғарыдан)"), ("score_asc", "Балл (төменнен)"), ("name", "Студент аты")],
                testFilter: true, cancellationToken: cancellationToken));
        });

    [HttpGet]
    public Task<IActionResult> Activity([FromQuery] ReportFilter filter, string? format, CancellationToken cancellationToken) =>
        Run(filter, async () =>
        {
            var report = await reports.GetStudentActivityAsync(UserId, filter, cancellationToken);
            if (IsCsv(format))
                return Csv("student-activity", ["Студент", "Барлық әрекет", "Материал", "Тест", "Тапсырма", "Белсенді күн", "Соңғы белсенділік", "Статус"],
                    report.All.Select(r => (IReadOnlyList<object?>)[r.StudentName, r.Actions, r.Materials, r.Tests, r.Assignments, r.ActiveDays, r.LastActivityAt, r.IsActive ? "Белсенді" : "Белсенді емес"]));
            return View(await PageAsync(filter, report, nameof(Activity), "Студент белсенділігі", "Тек студенттің өз оқу әрекеттері: материал аяқтау, тест жіберу, тапсырма жіберу. Оқытушының бағалауы кірмейді.",
                "Күн сүзгісі: әрекет уақыты (CompletedAt / SubmittedAt). Әдепкі кезең — соңғы 30 күн, ең ұзыны 366 күн.",
                ReportSorts.Activity, ActivityStatuses, [("actions", "Әрекет саны"), ("days", "Белсенді күн"), ("activity", "Соңғы белсенділік"), ("name", "Аты бойынша")],
                period: report, cancellationToken: cancellationToken));
        });

    [HttpGet]
    public Task<IActionResult> Xp([FromQuery] ReportFilter filter, string? format, CancellationToken cancellationToken) =>
        Run(filter, async () =>
        {
            var report = await reports.GetXpAchievementsAsync(UserId, filter, cancellationToken);
            if (IsCsv(format))
                return Csv("course-xp", ["Студент", "Курс XP", "Материал XP", "Тест XP", "Тапсырма XP", "Курс аяқтау XP", "XP жазбалары", "Соңғы XP (UTC)"],
                    report.All.Select(r => (IReadOnlyList<object?>)[r.StudentName, r.CourseXp, r.MaterialsXp, r.TestsXp, r.AssignmentsXp, r.CourseCompletionXp, r.Events, r.LastXpAt]));
            return View(await PageAsync(filter, report, nameof(Xp), "XP және жетістіктер", "Тек сіздің курстарыңызда жиналған XP. Жетістіктер платформа деңгейінде — бөлек көрсетіледі.",
                "Күн сүзгісі: XP оқиғасының уақыты (XpEvent.OccurredAt).",
                ReportSorts.Xp, [], [("xp", "Курс XP"), ("events", "Жазба саны"), ("recent", "Соңғы XP"), ("name", "Аты бойынша")],
                cancellationToken: cancellationToken));
        });

    private async Task<IActionResult> Run(ReportFilter filter, Func<Task<IActionResult>> action)
    {
        if (!ModelState.IsValid)
        {
            // Жарамсыз query мәндері (мысалы, қате күн) — 500 емес, сүзгісіз есеп + ескерту.
            TempData["Error"] = "Кейбір сүзгі мәндері жарамсыз болды және еленбеді.";
            ModelState.Clear();
        }
        try { return await action(); }
        catch (ReportScopeException) { return NotFound(); }
    }

    private async Task<ReportPage<T>> PageAsync<T>(ReportFilter filter, T report, string action, string title, string description, string dateNote,
        IReadOnlyCollection<string> sortKeys, (string, string)[] statuses, (string, string)[] sorts,
        bool testFilter = false, bool search = true, bool student = true, object? period = null, CancellationToken cancellationToken = default)
    {
        var scope = await reports.GetScopeAsync(UserId, filter, statuses.Select(x => x.Item1).ToArray(), sortKeys, cancellationToken);
        var periodLabel = period switch
        {
            StudentActivityReport a => $"{a.From:dd.MM.yyyy} – {a.To:dd.MM.yyyy} ({clock.ZoneLabel})",
            TeacherSummaryReport s => $"{s.From:dd.MM.yyyy} – {s.To:dd.MM.yyyy} ({clock.ZoneLabel})",
            _ => null
        };
        return new ReportPage<T>
        {
            Action = action, Title = title, Description = description, DateNote = dateNote, Scope = scope, Filter = filter, Report = report,
            Statuses = statuses, Sorts = sorts, ShowTestFilter = testFilter, ShowSearch = search, ShowStudentFilter = student, PeriodLabel = periodLabel
        };
    }

    private static bool IsCsv(string? format) => string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase);

    private FileContentResult Csv(string name, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)
    {
        var list = rows.ToList();
        if (list.Count > CsvExport.MaxRows) Response.Headers["X-Qadam-Truncated"] = CsvExport.MaxRows.ToString();
        return File(CsvExport.Write(headers, list), "text/csv; charset=utf-8", $"qadam-{name}-{clock.Today:yyyy-MM-dd}.csv");
    }
}
