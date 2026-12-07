using System.Text;
using Microsoft.EntityFrameworkCore;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Services.Analytics;
using Qadam.Services.Gamification;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>Оқытушы есептері: метрика формулалары, оқытушылар арасындағы оқшаулау, CSV қауіпсіздігі.</summary>
public sealed class AnalyticsReportTests
{
    private sealed record World(TestDatabase T, GamificationKit Kit, string TeacherA, string TeacherB, int CourseA, int CourseB, string S1, string S2, int ResourceA, int TestA);

    /// <summary>Teacher A: курс A (2 студент, S1 аяқтаған). Teacher B: курс B (S1 тіркелген, XP бар).</summary>
    private static async Task<World> BuildAsync()
    {
        var t = new TestDatabase(); await t.InitializeAsync();
        var d = await TestData.CreateCourseAsync(t.Db);
        await AchievementCatalog.SyncAsync(t.Db);
        var s2 = TestData.NewUser("s2"); s2.FullName = "Екінші Студент";
        var teacherB = TestData.NewUser("teacherB");
        t.Db.Users.AddRange(s2, teacherB);
        var category = await t.Db.CourseCategories.FirstAsync();
        var courseB = new Course { Title = "B Course", Slug = "b-course", ShortDescription = "S", Description = "D", TeacherId = teacherB.Id, CategoryId = category.Id, Status = PublicationStatus.Published };
        courseB.Topics.Add(new Topic { Title = "T", Order = 1, Status = PublicationStatus.Published, Resources = { new Resource { Title = "B lesson", Order = 1, Type = ResourceType.TextLesson, Content = "C", Status = PublicationStatus.Published } } });
        t.Db.Courses.Add(courseB);
        await t.Db.SaveChangesAsync();
        await GamificationKit.EnrollAsync(t.Db, d.Course.Id, d.Student.Id);
        await GamificationKit.EnrollAsync(t.Db, d.Course.Id, s2.Id);
        await GamificationKit.EnrollAsync(t.Db, courseB.Id, d.Student.Id);
        var kit = new GamificationKit(t.Db);
        var test = await TestData.AddTestAsync(t.Db, d.Course);

        await kit.Progress.CompleteResourceAsync(d.Resource.Id, d.Student.Id);              // S1: курс A аяқталды
        await kit.TakeTestAsync(test, d.Student.Id, correct: 2);                             // S1: 100% өтті
        await kit.TakeTestAsync(test, s2.Id, correct: 0);                                    // S2: 0% өтпеді
        await kit.Progress.CompleteResourceAsync(courseB.Topics.First().Resources.First().Id, d.Student.Id); // курс B XP
        return new World(t, kit, d.Teacher.Id, teacherB.Id, d.Course.Id, courseB.Id, d.Student.Id, s2.Id, d.Resource.Id, test.Id);
    }

    [Fact]
    public void Metrics_HandleZeroDenominators()
    {
        Assert.Null(ReportMetrics.Rate(0, 0));
        Assert.Null(ReportMetrics.Average([]));
        Assert.Equal(50, ReportMetrics.Rate(1, 2));
        Assert.Equal(0, ReportMetrics.ScorePercent(3, 0));
        Assert.Equal("—", ReportMetrics.Format(null));
    }

    [Fact]
    public void Csv_HasBom_EscapesValues_AndNeutralisesFormulas()
    {
        var bytes = CsvExport.Write(["Аты", "Мән"], [["=HYPERLINK(\"http://x\")", -5], ["Қ, \"дәйексөз\"", "@cmd"], ["+1", "-x"]]);
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes[3..]);
        var lines = text.Split("\r\n");
        Assert.Equal("Аты,Мән", lines[0]);
        Assert.Equal("\"'=HYPERLINK(\"\"http://x\"\")\",-5", lines[1]); // формула мәтінге айналды, сан өзгермеді
        Assert.Equal("\"Қ, \"\"дәйексөз\"\"\",'@cmd", lines[2]);
        Assert.Equal("'+1,'-x", lines[3]);
    }

    [Fact]
    public void Csv_IsCappedAtMaxRows()
    {
        var rows = Enumerable.Range(0, CsvExport.MaxRows + 50).Select(i => (IReadOnlyList<object?>)[i]);
        var text = Encoding.UTF8.GetString(CsvExport.Write(["n"], rows));
        Assert.Equal(CsvExport.MaxRows + 1, text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task Reports_AreIsolatedBetweenTeachers()
    {
        var w = await BuildAsync(); await using var _ = w.T;
        await Assert.ThrowsAsync<ReportScopeException>(() => w.Kit.Reports.GetCourseProgressAsync(w.TeacherB, new ReportFilter { CourseId = w.CourseA }));
        await Assert.ThrowsAsync<ReportScopeException>(() => w.Kit.Reports.GetTestResultsAsync(w.TeacherB, new ReportFilter { TestId = w.TestA }));

        var summaryB = await w.Kit.Reports.GetSummaryAsync(w.TeacherB, new ReportFilter());
        Assert.Equal(["B Course"], summaryB.Courses.Select(x => x.Title));
        var testsB = await w.Kit.Reports.GetTestResultsAsync(w.TeacherB, new ReportFilter());
        Assert.Equal(0, testsB.Attempts);
        var xpB = await w.Kit.Reports.GetXpAchievementsAsync(w.TeacherB, new ReportFilter());
        Assert.Equal(60, xpB.TotalCourseXp); // тек курс B XP-і: материал 10 + курс аяқтау 50 (курс A XP-і кірмейді)
    }

    [Fact]
    public async Task CourseProgress_ComputesCompletionAndAverageProgress()
    {
        var w = await BuildAsync(); await using var _ = w.T;
        var report = await w.Kit.Reports.GetCourseProgressAsync(w.TeacherA, new ReportFilter());
        Assert.Equal(2, report.Enrollments);
        Assert.Equal(50, report.CompletionRate);
        Assert.Equal(50, report.AverageProgress);
        Assert.Equal(ProgressStatus.Completed, report.All.Single(x => x.StudentId == w.S1).Status);
        Assert.Equal(ProgressStatus.NotStarted, report.All.Single(x => x.StudentId == w.S2).Status);

        var completedOnly = await w.Kit.Reports.GetCourseProgressAsync(w.TeacherA, new ReportFilter { Status = "completed" });
        Assert.Single(completedOnly.All);
        var invalid = new ReportFilter { Status = "<script>", Sort = "drop table", Page = -4 };
        var safe = await w.Kit.Reports.GetCourseProgressAsync(w.TeacherA, invalid);
        Assert.Equal(2, safe.All.Count);
        Assert.Null(invalid.Status);
        Assert.Equal(1, invalid.Page);
    }

    [Fact]
    public async Task TestResults_UseSnapshots_AndCountQuestionErrors()
    {
        var w = await BuildAsync(); await using var _ = w.T;
        var report = await w.Kit.Reports.GetTestResultsAsync(w.TeacherA, new ReportFilter { TestId = w.TestA });
        Assert.Equal(2, report.Attempts);
        Assert.Equal(50, report.PassRate);
        Assert.Equal(50, report.AverageScore);
        Assert.Equal(2, report.QuestionErrors.Count);
        Assert.All(report.QuestionErrors, q => Assert.Equal((2, 1, 50.0), (q.Answers, q.Wrong, q.ErrorRate!.Value)));

        // Тест кейін өзгертілсе де нәтиже snapshot-тан алынады.
        var test = await w.T.Db.Tests.SingleAsync(x => x.Id == w.TestA);
        test.Title = "Өзгертілген атау"; await w.T.Db.SaveChangesAsync();
        var after = await w.Kit.Reports.GetTestResultsAsync(w.TeacherA, new ReportFilter { TestId = w.TestA });
        Assert.All(after.All, a => Assert.Equal("Test", a.TestTitle));
        var failedOnly = await w.Kit.Reports.GetTestResultsAsync(w.TeacherA, new ReportFilter { Status = "failed" });
        Assert.Equal([w.S2], failedOnly.All.Select(x => x.StudentId));
    }

    [Fact]
    public async Task StudentActivity_CountsOnlyStudentActions_NotTeacherGrading()
    {
        var w = await BuildAsync(); await using var _ = w.T;
        var assignment = await GamificationKit.AddAssignmentAsync(w.T.Db, await w.T.Db.Courses.SingleAsync(x => x.Id == w.CourseA));
        var submission = await w.Kit.Assignments.SubmitAsync(assignment.Id, w.S2, "answer", null, null);
        var before = await w.Kit.Reports.GetStudentActivityAsync(w.TeacherA, new ReportFilter());
        await w.Kit.Assignments.GradeAsync(submission.Id, w.TeacherA, 90, "ok", false);
        var after = await w.Kit.Reports.GetStudentActivityAsync(w.TeacherA, new ReportFilter());

        Assert.Equal(before.TotalActions, after.TotalActions); // бағалау студент белсенділігіне кірмейді
        Assert.Equal(2, after.ActiveStudents);
        Assert.Equal(100, after.ActiveRate);
        var s1 = after.All.Single(x => x.StudentId == w.S1);
        Assert.Equal((1, 1, 0), (s1.Materials, s1.Tests, s1.Assignments)); // курс B материалы teacher A есебіне кірмейді
        Assert.Equal(30, after.Trend.Labels.Count);
        Assert.Contains(after.Heatmap.SelectMany(x => x), c => c is { Actions: > 0 });
    }

    [Fact]
    public async Task Summary_UsesDistinctStudentsInTotal()
    {
        var w = await BuildAsync(); await using var _ = w.T;
        var c2 = new Course { Title = "A2", Slug = "a2", ShortDescription = "S", Description = "D", TeacherId = w.TeacherA, CategoryId = (await w.T.Db.CourseCategories.FirstAsync()).Id, Status = PublicationStatus.Published };
        w.T.Db.Courses.Add(c2); await w.T.Db.SaveChangesAsync();
        await GamificationKit.EnrollAsync(w.T.Db, c2.Id, w.S1);
        var summary = await w.Kit.Reports.GetSummaryAsync(w.TeacherA, new ReportFilter());
        Assert.Equal(2, summary.Courses.Count);
        Assert.Equal(2, summary.Total.Enrolled); // S1 екі курста — бір рет саналады
        Assert.Null(summary.Courses.Single(x => x.Title == "A2").PassRate); // тесті жоқ курс: 0% емес, "дерек жоқ"
        Assert.Equal(2, summary.Total.Attempts);
    }

    [Fact]
    public void Heatmap_AlignsWeeksFromMonday()
    {
        var from = new DateOnly(2026, 12, 2); // сәрсенбі
        var to = new DateOnly(2026, 12, 13);
        var map = TeacherReportService.BuildHeatmap(from, to, new Dictionary<DateOnly, int> { [from] = 1, [to] = 4 });
        Assert.Equal(2, map.Count);
        Assert.Null(map[0][0]); // дүйсенбі кезеңнен тыс
        Assert.Equal(1, map[0][2]!.Level);
        Assert.Equal(4, map[1][6]!.Level);
    }
}
