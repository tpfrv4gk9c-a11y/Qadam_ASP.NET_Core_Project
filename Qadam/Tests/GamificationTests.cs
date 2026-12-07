using Microsoft.EntityFrameworkCore;
using Qadam.Models.Common;
using Qadam.Models.Gamification;
using Qadam.Models.Learning;
using Qadam.Options;
using Qadam.Services.Gamification;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>Phase 02: XP ledger ережелері, курс аяқтау, деңгей, streak, жетістіктер (бір DbContext, in-memory SQLite).</summary>
public sealed class GamificationTests
{
    private static async Task<(TestDatabase T, GamificationKit Kit, (Qadam.Models.Identity.ApplicationUser Teacher, Qadam.Models.Identity.ApplicationUser Student, Course Course, Resource Resource) D)> SetupAsync(TimeProvider? time = null, GamificationOptions? options = null)
    {
        var t = new TestDatabase(); await t.InitializeAsync();
        var d = await TestData.CreateCourseAsync(t.Db);
        await GamificationKit.EnrollAsync(t.Db, d.Course.Id, d.Student.Id);
        await AchievementCatalog.SyncAsync(t.Db);
        return (t, new GamificationKit(t.Db, time, options), d);
    }

    // ---------------- XP ережелері ----------------

    [Fact]
    public async Task ResourceCompletion_AwardsXpOnce_WithCourseAndOriginalTimestamp()
    {
        var (t, kit, d) = await SetupAsync(); await using var _ = t;
        var extra = await GamificationKit.AddResourceAsync(t.Db, d.Course, "Second");
        Assert.True(await kit.Progress.CompleteResourceAsync(d.Resource.Id, d.Student.Id));
        Assert.False(await kit.Progress.CompleteResourceAsync(d.Resource.Id, d.Student.Id)); // қайта аяқтау / double click
        var ledger = await t.Db.XpEvents.SingleAsync();
        var progress = await t.Db.ResourceProgress.SingleAsync();
        Assert.Equal(XpRuleCodes.ResourceCompleted, ledger.RuleCode);
        Assert.Equal(10, ledger.Points);
        Assert.Equal(d.Course.Id, ledger.CourseId);
        Assert.Equal(progress.CompletedAt, ledger.OccurredAt, TimeSpan.FromSeconds(1));
        Assert.Equal(10, kit.TotalXp(d.Student.Id));
        Assert.NotEqual(extra.Id, d.Resource.Id);
    }

    [Fact]
    public async Task CompletingAllRequiredMaterials_CompletesCourseOnce_AndAwardsCourseXp()
    {
        var (t, kit, d) = await SetupAsync(); await using var _ = t;
        await GamificationKit.AddResourceAsync(t.Db, d.Course, "Optional", required: false);
        Assert.True(await kit.Progress.CompleteResourceAsync(d.Resource.Id, d.Student.Id));

        var completion = await t.Db.CourseCompletions.SingleAsync();
        Assert.Equal(1, completion.RequiredResourcesAtCompletion);
        Assert.Equal(60, kit.TotalXp(d.Student.Id)); // 10 материал + 50 курс
        Assert.Single(t.Db.XpEvents.Where(x => x.RuleCode == XpRuleCodes.CourseCompleted));
        Assert.Single(t.Db.AnalyticsEvents); // Phase 01 analytics мінез-құлқы өзгермеген

        // Жаңа міндетті материал қосылса да тарихи аяқтау мен XP сақталады, қайта аяқтау қайта XP бермейді.
        var added = await GamificationKit.AddResourceAsync(t.Db, d.Course, "Later");
        Assert.True(await kit.Progress.CompleteResourceAsync(added.Id, d.Student.Id));
        Assert.Single(t.Db.CourseCompletions);
        Assert.Equal(70, kit.TotalXp(d.Student.Id));
    }

    [Fact]
    public async Task CourseWithoutRequiredMaterials_IsNeverCompleted()
    {
        var (t, kit, d) = await SetupAsync(); await using var _ = t;
        d.Resource.IsRequired = false; await t.Db.SaveChangesAsync();
        Assert.True(await kit.Progress.CompleteResourceAsync(d.Resource.Id, d.Student.Id));
        Assert.Empty(t.Db.CourseCompletions);
        Assert.Equal(10, kit.TotalXp(d.Student.Id));
    }

    [Fact]
    public async Task Test_FailedAttemptGivesNoXp_FirstPassGives30_RepeatPassGivesNothing()
    {
        var (t, kit, d) = await SetupAsync(); await using var _ = t;
        var test = await TestData.AddTestAsync(t.Db, d.Course); // 2 сұрақ, өту шегі 50%

        var failed = await kit.TakeTestAsync(test, d.Student.Id, correct: 0);
        Assert.False(failed.Passed);
        Assert.Equal(0, kit.TotalXp(d.Student.Id));

        var passed = await kit.TakeTestAsync(test, d.Student.Id, correct: 1);
        Assert.True(passed.Passed);
        Assert.Equal(30, kit.TotalXp(d.Student.Id));

        var again = await kit.TakeTestAsync(test, d.Student.Id, correct: 2);
        Assert.True(again.Passed);
        Assert.Equal(30, kit.TotalXp(d.Student.Id)); // логикалық тест бойынша бір рет
        var ledger = await t.Db.XpEvents.SingleAsync();
        Assert.Equal(test.Id.ToString(), ledger.SourceId);
    }

    [Fact]
    public async Task Assignment_XpGoesToStudentOnlyOnFirstPassingFinalGrade_RegradeDoesNotChangeLedger()
    {
        var (t, kit, d) = await SetupAsync(); await using var _ = t;
        var assignment = await GamificationKit.AddAssignmentAsync(t.Db, d.Course, maxScore: 10);

        var first = await kit.Assignments.SubmitAsync(assignment.Id, d.Student.Id, "v1", null, null);
        Assert.Equal(0, kit.TotalXp(d.Student.Id)); // жіберудің өзі XP бермейді
        await kit.Assignments.GradeAsync(first.Id, d.Teacher.Id, 5, "аз", revisionRequired: false); // 50% < 60%, қорытынды баға
        Assert.Equal(0, kit.TotalXp(d.Student.Id));
        await kit.Assignments.GradeAsync(first.Id, d.Teacher.Id, 5, "қайта тапсырыңыз", revisionRequired: true);

        var second = await kit.Assignments.SubmitAsync(assignment.Id, d.Student.Id, "v2", null, null);
        await kit.Assignments.GradeAsync(second.Id, d.Teacher.Id, 8, "жақсы, бірақ түзетіңіз", revisionRequired: true); // қорытынды баға емес
        Assert.Equal(0, kit.TotalXp(d.Student.Id));

        var third = await kit.Assignments.SubmitAsync(assignment.Id, d.Student.Id, "v3", null, null);
        await kit.Assignments.GradeAsync(third.Id, d.Teacher.Id, 6, "өтті", revisionRequired: false); // дәл 60%
        Assert.Equal(40, kit.TotalXp(d.Student.Id));
        await kit.Assignments.GradeAsync(third.Id, d.Teacher.Id, 10, "қайта бағалау", revisionRequired: false);
        await kit.Assignments.GradeAsync(third.Id, d.Teacher.Id, 2, "төмендетілді", revisionRequired: false);

        var ledger = await t.Db.XpEvents.SingleAsync();
        Assert.Equal(d.Student.Id, ledger.UserId);
        Assert.Equal(40, ledger.Points); // қайта бағалау ledger-ді өзгертпейді (revocation жоқ)
        Assert.Equal(0, kit.TotalXp(d.Teacher.Id));
    }

    [Fact]
    public async Task XpAmounts_AreCopiedIntoLedger_ConfigChangeDoesNotRewriteHistory()
    {
        var (t, kit, d) = await SetupAsync(options: new GamificationOptions { ResourceCompletedXp = 15, CourseCompletedXp = 0 }); await using var _ = t;
        await kit.Progress.CompleteResourceAsync(d.Resource.Id, d.Student.Id);
        Assert.Equal(15, kit.TotalXp(d.Student.Id));
        var later = new GamificationKit(t.Db); // әдепкі 10 XP
        Assert.Equal(15, later.TotalXp(d.Student.Id));
        Assert.Equal(15, (await later.Gamification.GetLevelAsync(d.Student.Id)).TotalXp);
    }

    [Fact]
    public async Task XpLedger_IsImmutable()
    {
        var (t, kit, d) = await SetupAsync(); await using var _ = t;
        await kit.Progress.CompleteResourceAsync(d.Resource.Id, d.Student.Id);
        var entry = await t.Db.XpEvents.FirstAsync();
        entry.Points = 1000;
        await Assert.ThrowsAsync<InvalidOperationException>(() => t.Db.SaveChangesAsync());
        t.Db.ChangeTracker.Clear();
        t.Db.XpEvents.Remove(await t.Db.XpEvents.FirstAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => t.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_RejectsDuplicateAwardForSameRuleAndSource()
    {
        var (t, _, d) = await SetupAsync(); await using var __ = t;
        t.Db.XpEvents.AddRange(
            new XpEvent { UserId = d.Student.Id, EventKey = "a", RuleCode = XpRuleCodes.TestFirstPass, SourceType = "Test", SourceId = "1", Points = 30 },
            new XpEvent { UserId = d.Student.Id, EventKey = "b", RuleCode = XpRuleCodes.TestFirstPass, SourceType = "Test", SourceId = "1", Points = 30 });
        await Assert.ThrowsAsync<DbUpdateException>(() => t.Db.SaveChangesAsync());
    }

    // ---------------- Деңгей ----------------

    [Theory]
    [InlineData(0, 1, 0, 100)]
    [InlineData(99, 1, 99, 1)]
    [InlineData(100, 2, 0, 100)]
    [InlineData(250, 3, 50, 50)]
    [InlineData(1000, 11, 0, 100)]
    public void Level_Formula_IsCentral(int xp, int level, int into, int toNext)
    {
        var info = LevelInfo.From(xp, 100);
        Assert.Equal(level, info.Level);
        Assert.Equal(into, info.XpIntoLevel);
        Assert.Equal(toNext, info.XpToNextLevel);
        Assert.Equal(level * 100 - xp, info.XpToNextLevel);
    }

    [Fact]
    public void Level_UsesConfiguredXpPerLevel()
    {
        var info = LevelInfo.From(120, 50);
        Assert.Equal(3, info.Level);
        Assert.Equal(30, info.XpToNextLevel);
    }

    // ---------------- Streak ----------------

    [Fact]
    public void Streak_CountsFromToday_KeepsYesterdayUntilDayEnds_AndBreaksOnGap()
    {
        var today = new DateOnly(2026, 12, 7);
        Assert.Equal((3, 3), StreakService.Compute([today, today.AddDays(-1), today.AddDays(-2)], today));
        Assert.Equal((2, 2), StreakService.Compute([today.AddDays(-1), today.AddDays(-2)], today)); // бүгін әлі белсенді емес
        Assert.Equal((0, 4), StreakService.Compute([today.AddDays(-2), today.AddDays(-3), today.AddDays(-4), today.AddDays(-5)], today));
        Assert.Equal((1, 2), StreakService.Compute([today, today.AddDays(-2), today.AddDays(-3)], today));
        Assert.Equal((0, 0), StreakService.Compute([], today));
    }

    [Fact]
    public async Task Streak_UsesConfiguredTimeZoneForDayBoundaries()
    {
        // 2026-12-06 20:30 UTC = 2026-12-07 01:30 Алматы (UTC+5).
        var time = new ManualTime(new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero));
        var (t, kit, d) = await SetupAsync(time, new GamificationOptions { TimeZoneId = "Asia/Almaty" }); await using var _ = t;
        t.Db.ResourceProgress.Add(new ResourceProgress { ResourceId = d.Resource.Id, StudentId = d.Student.Id, CompletedAt = new DateTime(2026, 12, 6, 20, 30, 0, DateTimeKind.Utc) });
        await t.Db.SaveChangesAsync();
        var streak = await kit.Streaks.GetAsync(d.Student.Id);
        Assert.Equal(new DateOnly(2026, 12, 7), streak.LastActiveDate);
        Assert.Equal(1, streak.Current);

        var utc = new GamificationKit(t.Db, time, new GamificationOptions { TimeZoneId = "UTC" });
        Assert.Equal(new DateOnly(2026, 12, 6), (await utc.Streaks.GetAsync(d.Student.Id)).LastActiveDate);

        time.Now = new DateTimeOffset(2026, 12, 9, 6, 0, 0, TimeSpan.Zero); // 2 күннен кейін — үзілді, тарих өзгермейді
        var later = await kit.Streaks.GetAsync(d.Student.Id);
        Assert.Equal(0, later.Current);
        Assert.Equal(1, later.Longest);
        Assert.Equal(7, later.Last7Days.Count);
    }

    // ---------------- Жетістіктер ----------------

    [Fact]
    public async Task AchievementCatalog_SyncIsIdempotent_AndHas17Codes()
    {
        var (t, _, _) = await SetupAsync(); await using var __ = t;
        Assert.Equal(0, await AchievementCatalog.SyncAsync(t.Db));
        Assert.Equal(17, await t.Db.Achievements.CountAsync(x => x.IsActive));
        Assert.Equal(17, AchievementCatalog.All.Select(x => x.Code).Distinct().Count());
        string[] expected = ["FIRST_STEP", "STUDY_5", "STUDY_20", "FIRST_TEST", "PERFECT_SCORE", "TEST_MASTER", "FIRST_ASSIGNMENT", "CODER", "FIRST_COURSE", "XP_100", "XP_500", "XP_1000", "LEVEL_5", "LEVEL_10", "STREAK_3", "STREAK_7", "STREAK_30"];
        Assert.Equal(expected.Order(), AchievementCatalog.All.Select(x => x.Code).Order());
    }

    [Fact]
    public async Task Achievements_UnlockOnce_FromRealData_AndGiveNoXp()
    {
        var (t, kit, d) = await SetupAsync(); await using var _ = t;
        var test = await TestData.AddTestAsync(t.Db, d.Course);
        await kit.Progress.CompleteResourceAsync(d.Resource.Id, d.Student.Id);
        await kit.TakeTestAsync(test, d.Student.Id, correct: 2); // 100%

        var codes = await t.Db.UserAchievements.Where(x => x.UserId == d.Student.Id).Select(x => x.Achievement.Code).ToListAsync();
        Assert.Contains("FIRST_STEP", codes);
        Assert.Contains("FIRST_TEST", codes);
        Assert.Contains("PERFECT_SCORE", codes);
        Assert.Contains("FIRST_COURSE", codes);
        Assert.DoesNotContain("STUDY_5", codes);
        Assert.Equal(90, kit.TotalXp(d.Student.Id)); // 10 + 50 + 30, жетістіктер XP қоспайды

        var before = await t.Db.UserAchievements.CountAsync();
        Assert.Empty(await kit.Achievements.EvaluateAsync(d.Student.Id));
        Assert.Equal(before, await t.Db.UserAchievements.CountAsync());
    }

    [Fact]
    public async Task UnseenAchievements_AreReturnedOnlyOnce()
    {
        var (t, kit, d) = await SetupAsync(); await using var _ = t;
        await kit.Progress.CompleteResourceAsync(d.Resource.Id, d.Student.Id);
        var first = await kit.Achievements.TakeUnseenAsync(d.Student.Id);
        Assert.Contains(first, x => x.Code == "FIRST_STEP");
        Assert.Empty(await kit.Achievements.TakeUnseenAsync(d.Student.Id));
    }

    [Fact]
    public async Task LevelUpNotification_IsAcknowledgedOnlyOnce()
    {
        var (t, kit, d) = await SetupAsync(); await using var _ = t;
        t.Db.UserProfiles.Add(new Qadam.Models.Identity.UserProfile { UserId = d.Student.Id });
        await t.Db.SaveChangesAsync();
        Assert.True(await kit.Gamification.TryAcknowledgeLevelAsync(d.Student.Id, 2));
        Assert.False(await kit.Gamification.TryAcknowledgeLevelAsync(d.Student.Id, 2));
        Assert.False(await kit.Gamification.TryAcknowledgeLevelAsync(d.Student.Id, 1));
    }

    // ---------------- XP тарихы ----------------

    [Fact]
    public async Task XpHistory_FiltersByType_AndDate_AndIsOwnerScoped()
    {
        var (t, kit, d) = await SetupAsync(); await using var _ = t;
        var test = await TestData.AddTestAsync(t.Db, d.Course);
        await kit.Progress.CompleteResourceAsync(d.Resource.Id, d.Student.Id);
        await kit.TakeTestAsync(test, d.Student.Id, correct: 1);

        var all = await kit.Gamification.GetHistoryAsync(d.Student.Id, new XpHistoryFilter(null, null, null));
        Assert.Equal(3, all.Total);
        Assert.Equal(90, all.FilteredXp);
        var tests = await kit.Gamification.GetHistoryAsync(d.Student.Id, new XpHistoryFilter("test", null, null));
        Assert.Equal(30, tests.FilteredXp);
        Assert.Equal("Test", tests.Items.Single().SourceTitle);
        var future = await kit.Gamification.GetHistoryAsync(d.Student.Id, new XpHistoryFilter(null, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2), null));
        Assert.Equal(0, future.Total);
        var other = await kit.Gamification.GetHistoryAsync(d.Teacher.Id, new XpHistoryFilter(null, null, null));
        Assert.Equal(0, other.Total);
        var bogus = await kit.Gamification.GetHistoryAsync(d.Student.Id, new XpHistoryFilter("hack", null, null, Page: 999));
        Assert.Equal(3, bogus.Total); // белгісіз түр еленбейді, бет шекке келтіріледі
        Assert.Equal(1, bogus.Page);
    }
}
