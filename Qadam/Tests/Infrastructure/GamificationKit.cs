using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Identity;
using Qadam.Models.Learning;
using Qadam.Options;
using Qadam.Services.Analytics;
using Qadam.Services.Gamification;
using Qadam.Services.Implementations;

namespace Qadam.Tests.Infrastructure;

/// <summary>Басқарылатын уақыт (streak, апта, күн шекарасы тесттері үшін).</summary>
public sealed class ManualTime(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Phase 02 сервистерін DI-сыз, бір DbContext үстінде нақты конфигурациямен құрастырады.</summary>
public sealed class GamificationKit
{
    public GamificationKit(ApplicationDbContext db, TimeProvider? time = null, GamificationOptions? options = null)
    {
        Db = db;
        Options = Microsoft.Extensions.Options.Options.Create(options ?? new GamificationOptions());
        Clock = new LearningClock(time ?? TimeProvider.System, Options);
        Ledger = new XpLedger(db, Options);
        Streaks = new StreakService(db, Clock);
        Achievements = new AchievementService(db, Options, Streaks, Clock);
        Leaderboard = new LeaderboardService(db, Options, Clock);
        Gamification = new GamificationService(db, Options, Streaks, Achievements, Leaderboard, Clock);
        Analytics = new AnalyticsService(db);
        Progress = new ProgressService(db, Analytics, Ledger, Achievements);
        Tests = new TestService(db, Analytics, Ledger, Achievements);
        Assignments = new AssignmentService(db, Analytics, Ledger, Achievements, Options);
        Reconciliation = new XpReconciliationService(db, Ledger, Achievements, Options, NullLogger<XpReconciliationService>.Instance);
        Reports = new TeacherReportService(db, Clock);
    }

    public ApplicationDbContext Db { get; }
    public Microsoft.Extensions.Options.IOptions<GamificationOptions> Options { get; }
    public LearningClock Clock { get; }
    public XpLedger Ledger { get; }
    public StreakService Streaks { get; }
    public AchievementService Achievements { get; }
    public LeaderboardService Leaderboard { get; }
    public GamificationService Gamification { get; }
    public AnalyticsService Analytics { get; }
    public ProgressService Progress { get; }
    public TestService Tests { get; }
    public AssignmentService Assignments { get; }
    public XpReconciliationService Reconciliation { get; }
    public TeacherReportService Reports { get; }

    public int TotalXp(string userId) => Db.XpEvents.Where(x => x.UserId == userId).Sum(x => x.Points);

    public static async Task EnrollAsync(ApplicationDbContext db, int courseId, string studentId)
    {
        db.Enrollments.Add(new Enrollment { CourseId = courseId, StudentId = studentId });
        await db.SaveChangesAsync();
    }

    public static async Task<Resource> AddResourceAsync(ApplicationDbContext db, Course course, string title, bool required = true)
    {
        var topic = db.Topics.First(x => x.CourseId == course.Id);
        var resource = new Resource { TopicId = topic.Id, Title = title, Order = db.Resources.Count(x => x.TopicId == topic.Id) + 1, Type = ResourceType.TextLesson, Content = "C", Status = PublicationStatus.Published, IsRequired = required };
        db.Resources.Add(resource);
        await db.SaveChangesAsync();
        return resource;
    }

    public static async Task<Assignment> AddAssignmentAsync(ApplicationDbContext db, Course course, int maxScore = 100)
    {
        var assignment = new Assignment { CourseId = course.Id, Title = "Practice", Description = "D", MaxScore = maxScore, Status = AssignmentStatus.Published };
        db.Assignments.Add(assignment);
        await db.SaveChangesAsync();
        return assignment;
    }

    /// <summary>Тест әрекеті: correct — дұрыс жауап берілетін сұрақтар саны (TestData.AddTestAsync: 2 сұрақ, өту шегі 50%).</summary>
    public async Task<TestAttempt> TakeTestAsync(Test test, string studentId, int correct)
    {
        var attempt = await Tests.StartAsync(test.Id, studentId);
        var questions = Db.Questions.Where(x => x.TestId == test.Id).OrderBy(x => x.Order).Select(x => new { x.Id, Correct = x.Options.Single(o => o.IsCorrect).Id, Wrong = x.Options.First(o => !o.IsCorrect).Id }).ToList();
        var answers = questions.Select((q, i) => (q.Id, i < correct ? q.Correct : q.Wrong)).ToDictionary(x => x.Id, x => (int?)x.Item2);
        return await Tests.SubmitAsync(attempt.PublicId, studentId, answers);
    }

    /// <summary>In-memory DB-ге рөлдер мен Student рөліндегі пайдаланушыны қосады (leaderboard eligibility үшін).</summary>
    public static async Task<ApplicationUser> AddStudentAsync(ApplicationDbContext db, string id, string fullName, bool optIn = true, bool active = true, string? alias = null)
    {
        await EnsureRolesAsync(db);
        var user = TestData.NewUser(id);
        user.FullName = fullName;
        user.IsActive = active;
        db.Users.Add(user);
        db.UserProfiles.Add(new UserProfile { UserId = id, LeaderboardOptIn = optIn, LeaderboardAlias = alias });
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = db.Roles.Single(r => r.Name == Roles.Student).Id });
        await db.SaveChangesAsync();
        return user;
    }

    public static async Task EnsureRolesAsync(ApplicationDbContext db)
    {
        foreach (var role in Roles.All)
            if (!db.Roles.Any(x => x.Name == role)) db.Roles.Add(new IdentityRole { Name = role, NormalizedName = role.ToUpperInvariant() });
        await db.SaveChangesAsync();
    }

    public static async Task AddRoleAsync(ApplicationDbContext db, string userId, string role)
    {
        await EnsureRolesAsync(db);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = db.Roles.Single(r => r.Name == role).Id });
        await db.SaveChangesAsync();
    }
}
