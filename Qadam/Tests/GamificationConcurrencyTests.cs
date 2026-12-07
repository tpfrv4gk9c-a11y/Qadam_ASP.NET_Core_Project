using Microsoft.EntityFrameworkCore;
using Qadam.Models.Learning;
using Qadam.Services.Gamification;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>
/// Нақты файлдық SQLite + бөлек DbContext-тер: double click, бірнеше қойынды, retry сияқты параллель сұраныстар
/// XP-ті, курс аяқтауды және жетістікті екі рет бермейді және HTTP 500-ге әкелетін ерекшелік шығармайды.
/// </summary>
public sealed class GamificationConcurrencyTests
{
    private static async Task<(FileTestDatabase Db, int CourseId, int ResourceId, int TestId, int AssignmentId, string StudentId, string TeacherId)> SetupAsync()
    {
        var file = new FileTestDatabase(); await file.InitializeAsync();
        await using var db = file.CreateContext();
        var d = await TestData.CreateCourseAsync(db);
        await GamificationKit.EnrollAsync(db, d.Course.Id, d.Student.Id);
        await AchievementCatalog.SyncAsync(db);
        var test = await TestData.AddTestAsync(db, d.Course);
        var assignment = await GamificationKit.AddAssignmentAsync(db, d.Course, maxScore: 10);
        return (file, d.Course.Id, d.Resource.Id, test.Id, assignment.Id, d.Student.Id, d.Teacher.Id);
    }

    [Fact]
    public async Task ParallelResourceCompletion_AwardsXpAndCourseCompletionExactlyOnce()
    {
        var s = await SetupAsync(); await using var _ = s.Db;
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = s.Db.CreateContext();
            return await new GamificationKit(db).Progress.CompleteResourceAsync(s.ResourceId, s.StudentId);
        }));

        Assert.Single(results, x => x);
        await using var check = s.Db.CreateContext();
        Assert.Equal(1, await check.ResourceProgress.CountAsync());
        Assert.Equal(1, await check.XpEvents.CountAsync(x => x.RuleCode == XpRuleCodes.ResourceCompleted));
        Assert.Equal(1, await check.CourseCompletions.CountAsync());
        Assert.Equal(1, await check.XpEvents.CountAsync(x => x.RuleCode == XpRuleCodes.CourseCompleted));
        Assert.Equal(60, await check.XpEvents.SumAsync(x => x.Points));
        Assert.Equal(1, await check.UserAchievements.CountAsync(x => x.Achievement.Code == "FIRST_STEP"));
    }

    [Fact]
    public async Task ParallelPassingSubmitsOfDifferentAttempts_AwardTestXpOnce()
    {
        var s = await SetupAsync(); await using var _ = s.Db;
        // Екі қойындыда екі бөлек attempt: біреуі аяқталған соң екіншісі басталады, содан кейін екеуі де параллель жіберіледі.
        Guid first, second;
        await using (var db = s.Db.CreateContext())
        {
            var kit = new GamificationKit(db);
            first = (await kit.Tests.StartAsync(s.TestId, s.StudentId)).PublicId;
        }
        await using (var db = s.Db.CreateContext())
        {
            var kit = new GamificationKit(db);
            await kit.Tests.SubmitAsync(first, s.StudentId, new Dictionary<int, int?>()); // 0% — өтпеді
            second = (await kit.Tests.StartAsync(s.TestId, s.StudentId)).PublicId;
        }
        Dictionary<int, int?> answers;
        await using (var db = s.Db.CreateContext())
            answers = (await db.Questions.Where(x => x.TestId == s.TestId).Select(x => new { x.Id, Correct = x.Options.Where(o => o.IsCorrect).Select(o => o.Id).First() }).ToListAsync())
                .ToDictionary(x => x.Id, x => (int?)x.Correct);

        await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            await using var db = s.Db.CreateContext();
            await new GamificationKit(db).Tests.SubmitAsync(second, s.StudentId, answers);
        }));

        await using var check = s.Db.CreateContext();
        Assert.Equal(1, await check.XpEvents.CountAsync(x => x.RuleCode == XpRuleCodes.TestFirstPass));
        Assert.Equal(30, await check.XpEvents.Where(x => x.RuleCode == XpRuleCodes.TestFirstPass).SumAsync(x => x.Points));
    }

    [Fact]
    public async Task ParallelGrading_AwardsAssignmentXpOnce_ToStudent()
    {
        var s = await SetupAsync(); await using var _ = s.Db;
        int submissionId;
        await using (var db = s.Db.CreateContext())
            submissionId = (await new GamificationKit(db).Assignments.SubmitAsync(s.AssignmentId, s.StudentId, "answer", null, null)).Id;

        await Task.WhenAll(Enumerable.Range(0, 6).Select(async i =>
        {
            await using var db = s.Db.CreateContext();
            await new GamificationKit(db).Assignments.GradeAsync(submissionId, s.TeacherId, 6 + i % 5, "ok", revisionRequired: false);
        }));

        await using var check = s.Db.CreateContext();
        var ledger = await check.XpEvents.Where(x => x.RuleCode == XpRuleCodes.AssignmentPassed).ToListAsync();
        Assert.Single(ledger);
        Assert.Equal(s.StudentId, ledger[0].UserId);
    }

    [Fact]
    public async Task ParallelAchievementEvaluationAndReconciliation_DoNotDuplicate()
    {
        var s = await SetupAsync(); await using var _ = s.Db;
        await using (var db = s.Db.CreateContext())
        {
            db.ResourceProgress.Add(new ResourceProgress { ResourceId = s.ResourceId, StudentId = s.StudentId, CompletedAt = DateTime.UtcNow });
            await db.SaveChangesAsync(); // XP-сіз тарих (Phase 02-ге дейінгі сияқты)
        }

        await Task.WhenAll(Enumerable.Range(0, 4).Select(async i =>
        {
            await using var db = s.Db.CreateContext();
            var kit = new GamificationKit(db);
            if (i % 2 == 0) await kit.Reconciliation.ReconcileAsync();
            else await kit.Achievements.EvaluateAsync(s.StudentId);
        }));

        await using var check = s.Db.CreateContext();
        Assert.Equal(1, await check.XpEvents.CountAsync(x => x.RuleCode == XpRuleCodes.ResourceCompleted));
        Assert.Equal(await check.UserAchievements.Select(x => x.AchievementId).Distinct().CountAsync(), await check.UserAchievements.CountAsync());
        Assert.Equal(1, await check.UserAchievements.CountAsync(x => x.Achievement.Code == "FIRST_STEP"));
    }
}
