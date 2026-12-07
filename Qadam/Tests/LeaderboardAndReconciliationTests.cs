using Microsoft.EntityFrameworkCore;
using Qadam.Data.Identity;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Gamification;
using Qadam.Models.Learning;
using Qadam.Services.Gamification;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

public sealed class LeaderboardAndReconciliationTests
{
    private static XpEvent Xp(string userId, int points, DateTime at, int? courseId = null, string rule = XpRuleCodes.ResourceCompleted) => new()
    {
        UserId = userId, Points = points, OccurredAt = at, CourseId = courseId, RuleCode = rule,
        SourceType = XpRuleCodes.SourceTypeFor(rule), SourceId = Guid.NewGuid().ToString("N")[..8], EventKey = Guid.NewGuid().ToString("N")
    };

    // ---------------- Leaderboard ----------------

    [Fact]
    public async Task Leaderboard_OnlyOptedInActiveStudents_StableTieBreak_NoEmail()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync();
        var d = await TestData.CreateCourseAsync(t.Db);
        await GamificationKit.AddRoleAsync(t.Db, d.Teacher.Id, Roles.Teacher);
        var kit = new GamificationKit(t.Db);
        var now = DateTime.UtcNow;
        var aida = await GamificationKit.AddStudentAsync(t.Db, "aida", "Аида Серікова");
        var bota = await GamificationKit.AddStudentAsync(t.Db, "bota", "Бота Нұрланова", alias: "Bota");
        var hidden = await GamificationKit.AddStudentAsync(t.Db, "hidden", "Жасырын Студент", optIn: false);
        var blocked = await GamificationKit.AddStudentAsync(t.Db, "blocked", "Бұғатталған Студент", active: false);
        t.Db.UserProfiles.Add(new Qadam.Models.Identity.UserProfile { UserId = d.Teacher.Id, LeaderboardOptIn = true });
        t.Db.XpEvents.AddRange(
            Xp(aida.Id, 50, now.AddMinutes(-10)), Xp(bota.Id, 50, now.AddMinutes(-20)), // тең XP: Бота ертерек жетті
            Xp(hidden.Id, 500, now), Xp(blocked.Id, 900, now), Xp(d.Teacher.Id, 999, now));
        await t.Db.SaveChangesAsync();

        var board = await kit.Leaderboard.GetAsync(LeaderboardScope.AllTime, null, 1, aida.Id);
        Assert.Equal(["bota", "aida"], board.Rows.Select(x => x.UserId));
        Assert.Equal("Bota", board.Rows[0].DisplayName);
        Assert.Equal("Аида С.", board.Rows[1].DisplayName);
        Assert.DoesNotContain(board.Rows, r => r.DisplayName.Contains('@'));
        Assert.Equal(2, board.Current!.Rank);
        Assert.True(board.Current.IsCurrentUser);

        var hiddenView = await kit.Leaderboard.GetAsync(LeaderboardScope.AllTime, null, 1, hidden.Id);
        Assert.Null(hiddenView.Current);
        Assert.False(hiddenView.CurrentUserOptedIn);
    }

    [Fact]
    public async Task Leaderboard_WeekAndCourseScopes_UseOnlyMatchingLedgerRows()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync();
        var d = await TestData.CreateCourseAsync(t.Db);
        var time = new ManualTime(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero)); // сәрсенбі
        var kit = new GamificationKit(t.Db, time);
        var a = await GamificationKit.AddStudentAsync(t.Db, "a", "A One");
        var b = await GamificationKit.AddStudentAsync(t.Db, "b", "B Two");
        await GamificationKit.EnrollAsync(t.Db, d.Course.Id, a.Id);
        t.Db.XpEvents.AddRange(
            Xp(a.Id, 100, new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc), d.Course.Id), // өткен апта
            Xp(b.Id, 30, new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc)),              // осы апта, курссыз
            Xp(b.Id, 40, new DateTime(2026, 12, 8, 11, 0, 0, DateTimeKind.Utc), d.Course.Id)); // b курсқа тіркелмеген
        await t.Db.SaveChangesAsync();

        var week = await kit.Leaderboard.GetAsync(LeaderboardScope.Week, null, 1, a.Id);
        Assert.Equal(["b"], week.Rows.Select(x => x.UserId));
        Assert.Equal(70, week.Rows[0].Xp);

        var course = await kit.Leaderboard.GetAsync(LeaderboardScope.Course, d.Course.Id, 1, a.Id);
        Assert.Equal(LeaderboardScope.Course, course.Scope);
        Assert.Equal(["a"], course.Rows.Select(x => x.UserId)); // тек тіркелген студенттер, тек курс XP
        Assert.Equal(100, course.Rows[0].Xp);

        // Тіркелмеген курсты сұрау — өз курсына ауысады (бөтен курс рейтингі ашылмайды).
        var notEnrolled = await kit.Leaderboard.GetAsync(LeaderboardScope.Course, d.Course.Id, 1, b.Id);
        Assert.Equal(LeaderboardScope.AllTime, notEnrolled.Scope);
    }

    [Fact]
    public async Task LeaderboardPreference_DefaultsOff_RejectsEmailAlias()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync();
        var kit = new GamificationKit(t.Db);
        var s = await GamificationKit.AddStudentAsync(t.Db, "pref", "Pref User", optIn: false);
        Assert.False((await t.Db.UserProfiles.SingleAsync(x => x.UserId == s.Id)).LeaderboardOptIn);
        await BusinessAssert.AssertBusinessRuleAsync(() => kit.Gamification.SetLeaderboardPreferenceAsync(s.Id, true, "me@mail.com"));
        await kit.Gamification.SetLeaderboardPreferenceAsync(s.Id, true, "  Ниндзя  ");
        var profile = await t.Db.UserProfiles.AsNoTracking().SingleAsync(x => x.UserId == s.Id);
        Assert.True(profile.LeaderboardOptIn);
        Assert.Equal("Ниндзя", profile.LeaderboardAlias);
    }

    [Fact]
    public void PublicName_NeverShowsEmail()
    {
        Assert.Equal("Студент", LeaderboardService.PublicName(null, "someone@mail.kz"));
        Assert.Equal("Ерлан Б.", LeaderboardService.PublicName(null, "Ерлан Бекұлы"));
        Assert.Equal("Alias", LeaderboardService.PublicName(" Alias ", "Ерлан Бекұлы"));
    }

    // ---------------- Reconciliation / backfill ----------------

    [Fact]
    public async Task Reconciliation_BackfillsFromPersistedData_KeepsTimestamps_IsIdempotent()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync();
        var d = await TestData.CreateCourseAsync(t.Db);
        await GamificationKit.EnrollAsync(t.Db, d.Course.Id, d.Student.Id);
        await AchievementCatalog.SyncAsync(t.Db);
        var test = await TestData.AddTestAsync(t.Db, d.Course);
        var assignment = await GamificationKit.AddAssignmentAsync(t.Db, d.Course, maxScore: 10);
        // Phase 02-ге дейінгі тарих: курс мазмұны ертерек құрылған, әрекеттер кейін болған (XP жоқ).
        await t.Db.Database.ExecuteSqlRawAsync("UPDATE Resources SET CreatedAt = '2026-01-01 00:00:00', UpdatedAt = NULL; UPDATE Topics SET CreatedAt = '2026-01-01 00:00:00', UpdatedAt = NULL;");
        var completedAt = new DateTime(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc);
        var firstPass = new DateTime(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc);
        var gradedAt = new DateTime(2026, 3, 5, 9, 0, 0, DateTimeKind.Utc);
        t.Db.ResourceProgress.Add(new ResourceProgress { ResourceId = d.Resource.Id, StudentId = d.Student.Id, CompletedAt = completedAt });
        t.Db.TestAttempts.AddRange(
            new TestAttempt { TestId = test.Id, StudentId = d.Student.Id, IsCompleted = true, Passed = false, SubmittedAt = firstPass.AddDays(-1), TestTitleSnapshot = "T", EarnedPoints = 0, MaximumPoints = 2 },
            new TestAttempt { TestId = test.Id, StudentId = d.Student.Id, IsCompleted = true, Passed = true, SubmittedAt = firstPass, TestTitleSnapshot = "T", EarnedPoints = 1, MaximumPoints = 2 },
            new TestAttempt { TestId = test.Id, StudentId = d.Student.Id, IsCompleted = true, Passed = true, SubmittedAt = firstPass.AddDays(3), TestTitleSnapshot = "T", EarnedPoints = 2, MaximumPoints = 2 });
        t.Db.Submissions.Add(new Submission { AssignmentId = assignment.Id, StudentId = d.Student.Id, TextAnswer = "a", Status = SubmissionStatus.Graded, Score = 7, GradedAt = gradedAt, GradedById = d.Teacher.Id });
        await t.Db.SaveChangesAsync();
        var kit = new GamificationKit(t.Db);

        var preview = await kit.Reconciliation.PreviewAsync();
        Assert.Equal((1, 1, 1, 1), (preview.MissingResourceXp, preview.MissingTestXp, preview.MissingAssignmentXp, preview.MissingCourseCompletions));
        Assert.Empty(t.Db.XpEvents); // dry-run ештеңе жазбайды

        var applied = await kit.Reconciliation.ReconcileAsync();
        Assert.Equal(130, applied.XpAdded); // 10 + 30 + 40 + 50
        var ledger = await t.Db.XpEvents.AsNoTracking().ToListAsync();
        Assert.All(ledger, x => Assert.Equal(d.Student.Id, x.UserId)); // бағалаушы оқытушы XP алмайды
        Assert.Equal(completedAt, ledger.Single(x => x.RuleCode == XpRuleCodes.ResourceCompleted).OccurredAt);
        Assert.Equal(firstPass, ledger.Single(x => x.RuleCode == XpRuleCodes.TestFirstPass).OccurredAt);
        Assert.Equal(gradedAt, ledger.Single(x => x.RuleCode == XpRuleCodes.AssignmentPassed).OccurredAt);
        Assert.Equal(completedAt, (await t.Db.CourseCompletions.SingleAsync()).CompletedAt);
        Assert.True(applied.AchievementsAwarded > 0);

        var again = await kit.Reconciliation.ReconcileAsync();
        Assert.Equal(0, again.TotalMissing);
        Assert.Equal(0, again.XpAdded);
        Assert.Equal(4, await t.Db.XpEvents.CountAsync());
        var integrity = await kit.Reconciliation.GetIntegrityAsync();
        Assert.Equal(0, integrity.DuplicateGroups);
        Assert.Equal(130, integrity.TotalXp);
    }

    [Fact]
    public async Task Reconciliation_DoesNotFabricateCourseCompletion_WhenContentChangedAfterwards()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync();
        var d = await TestData.CreateCourseAsync(t.Db);
        await GamificationKit.EnrollAsync(t.Db, d.Course.Id, d.Student.Id);
        t.Db.ResourceProgress.Add(new ResourceProgress { ResourceId = d.Resource.Id, StudentId = d.Student.Id, CompletedAt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc) });
        await t.Db.SaveChangesAsync(); // материал CreatedAt = қазір > аяқтау уақыты → нақты аяқталу сәті белгісіз
        var kit = new GamificationKit(t.Db);

        var report = await kit.Reconciliation.ReconcileAsync();
        Assert.Equal(1, report.MissingResourceXp);
        Assert.Equal(0, report.MissingCourseCompletions);
        Assert.Equal(1, report.SkippedCourseCompletionsUnknownTime);
        Assert.Empty(t.Db.CourseCompletions);
    }

    [Fact]
    public async Task Reconciliation_IgnoresRevisionRequiredAndLowGrades()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync();
        var d = await TestData.CreateCourseAsync(t.Db);
        var assignment = await GamificationKit.AddAssignmentAsync(t.Db, d.Course, maxScore: 100);
        t.Db.Submissions.AddRange(
            new Submission { AssignmentId = assignment.Id, StudentId = d.Student.Id, Revision = 1, Status = SubmissionStatus.RevisionRequired, Score = 90, GradedAt = DateTime.UtcNow, GradedById = d.Teacher.Id },
            new Submission { AssignmentId = assignment.Id, StudentId = d.Student.Id, Revision = 2, Status = SubmissionStatus.Graded, Score = 59, GradedAt = DateTime.UtcNow, GradedById = d.Teacher.Id });
        await t.Db.SaveChangesAsync();
        Assert.Equal(0, (await new GamificationKit(t.Db).Reconciliation.PreviewAsync()).MissingAssignmentXp);
    }
}
