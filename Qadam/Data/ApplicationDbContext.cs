using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Qadam.Models.AI;
using Qadam.Models.Analytics;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Gamification;
using Qadam.Models.Identity;
using Qadam.Models.Learning;

namespace Qadam.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<CourseCategory> CourseCategories => Set<CourseCategory>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<ResourceProgress> ResourceProgress => Set<ResourceProgress>();
    public DbSet<CourseCompletion> CourseCompletions => Set<CourseCompletion>();
    public DbSet<Test> Tests => Set<Test>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<AnswerOption> AnswerOptions => Set<AnswerOption>();
    public DbSet<TestAttempt> TestAttempts => Set<TestAttempt>();
    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<XpEvent> XpEvents => Set<XpEvent>();
    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<UserAchievement> UserAchievements => Set<UserAchievement>();
    public DbSet<Recommendation> Recommendations => Set<Recommendation>();
    public DbSet<AiAnalysis> AiAnalyses => Set<AiAnalysis>();
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<AiStudyPlan> AiStudyPlans => Set<AiStudyPlan>();
    public DbSet<AiStudyPlanItem> AiStudyPlanItems => Set<AiStudyPlanItem>();
    public DbSet<AnalyticsEvent> AnalyticsEvents => Set<AnalyticsEvent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>().HasIndex(x => x.NormalizedEmail).IsUnique();
        builder.Entity<ApplicationUser>().Property(x => x.FullName).HasMaxLength(160);

        builder.Entity<UserProfile>()
            .HasOne(x => x.User).WithOne(x => x.Profile)
            .HasForeignKey<UserProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<UserProfile>().HasIndex(x => x.UserId).IsUnique();

        builder.Entity<CourseCategory>().HasIndex(x => x.Slug).IsUnique();
        builder.Entity<Course>().HasIndex(x => x.Slug).IsUnique();
        builder.Entity<Course>().HasIndex(x => new { x.TeacherId, x.Status });
        builder.Entity<Course>().HasOne(x => x.Teacher).WithMany()
            .HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Course>().HasOne(x => x.Category).WithMany(x => x.Courses)
            .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Topic>().HasIndex(x => new { x.CourseId, x.Order }).IsUnique();
        builder.Entity<Topic>().HasOne(x => x.Course).WithMany(x => x.Topics)
            .HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Resource>().HasIndex(x => new { x.TopicId, x.Order }).IsUnique();
        builder.Entity<Resource>().HasOne(x => x.Topic).WithMany(x => x.Resources)
            .HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Enrollment>().HasIndex(x => new { x.StudentId, x.CourseId }).IsUnique();
        builder.Entity<Enrollment>().HasOne(x => x.Course).WithMany(x => x.Enrollments)
            .HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Enrollment>().HasOne(x => x.Student).WithMany()
            .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<ResourceProgress>().HasIndex(x => new { x.StudentId, x.ResourceId }).IsUnique();
        builder.Entity<ResourceProgress>().HasOne(x => x.Resource).WithMany(x => x.ProgressRecords)
            .HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<ResourceProgress>().HasOne(x => x.Student).WithMany()
            .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Test>().HasOne(x => x.Course).WithMany(x => x.Tests)
            .HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Test>().HasOne(x => x.Topic).WithMany(x => x.Tests)
            .HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.SetNull);
        builder.Entity<Question>().HasIndex(x => new { x.TestId, x.Order }).IsUnique();
        builder.Entity<Question>().HasOne(x => x.Test).WithMany(x => x.Questions)
            .HasForeignKey(x => x.TestId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AnswerOption>().HasIndex(x => new { x.QuestionId, x.Order }).IsUnique();
        builder.Entity<AnswerOption>().HasOne(x => x.Question).WithMany(x => x.Options)
            .HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<TestAttempt>().HasIndex(x => x.PublicId).IsUnique();
        builder.Entity<TestAttempt>().HasIndex(x => new { x.StudentId, x.TestId, x.StartedAt });
        builder.Entity<TestAttempt>().HasOne(x => x.Test).WithMany(x => x.Attempts)
            .HasForeignKey(x => x.TestId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<TestAttempt>().HasOne(x => x.Student).WithMany()
            .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AttemptAnswer>().HasIndex(x => new { x.TestAttemptId, x.QuestionId }).IsUnique();
        builder.Entity<AttemptAnswer>().HasOne(x => x.TestAttempt).WithMany(x => x.Answers)
            .HasForeignKey(x => x.TestAttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AttemptAnswer>().HasOne(x => x.Question).WithMany()
            .HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AttemptAnswer>().HasOne(x => x.SelectedAnswerOption).WithMany()
            .HasForeignKey(x => x.SelectedAnswerOptionId).OnDelete(DeleteBehavior.SetNull);

        builder.Entity<Assignment>().HasOne(x => x.Course).WithMany(x => x.Assignments)
            .HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Assignment>().HasOne(x => x.Topic).WithMany()
            .HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.SetNull);
        builder.Entity<Submission>().HasIndex(x => new { x.AssignmentId, x.StudentId, x.Revision }).IsUnique();
        builder.Entity<Submission>().ToTable(t => t.HasCheckConstraint("CK_Submission_Score", "Score IS NULL OR Score >= 0"));
        builder.Entity<Submission>().HasOne(x => x.Assignment).WithMany(x => x.Submissions)
            .HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Submission>().HasOne(x => x.Student).WithMany()
            .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Submission>().HasOne(x => x.GradedBy).WithMany()
            .HasForeignKey(x => x.GradedById).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<XpEvent>().HasIndex(x => x.EventKey).IsUnique();
        // Бизнес-ереже деңгейіндегі қорғаныс: бір студент + бір ереже + бір логикалық дереккөз (resource/test/assignment/course) → бір марапат.
        builder.Entity<XpEvent>().HasIndex(x => new { x.UserId, x.RuleCode, x.SourceId }).IsUnique();
        builder.Entity<XpEvent>().HasIndex(x => new { x.UserId, x.OccurredAt });
        builder.Entity<XpEvent>().HasIndex(x => new { x.CourseId, x.OccurredAt });
        builder.Entity<XpEvent>().HasIndex(x => x.OccurredAt);
        builder.Entity<XpEvent>().HasOne(x => x.Course).WithMany()
            .HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<CourseCompletion>().HasIndex(x => new { x.StudentId, x.CourseId }).IsUnique();
        builder.Entity<CourseCompletion>().HasIndex(x => new { x.CourseId, x.CompletedAt });
        builder.Entity<CourseCompletion>().HasOne(x => x.Course).WithMany()
            .HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<CourseCompletion>().HasOne(x => x.Student).WithMany()
            .HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<XpEvent>().HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Achievement>().HasIndex(x => x.Code).IsUnique();
        builder.Entity<UserAchievement>().HasIndex(x => new { x.UserId, x.SeenAt });
        builder.Entity<UserAchievement>().HasIndex(x => new { x.UserId, x.AchievementId }).IsUnique();
        builder.Entity<UserAchievement>().HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<UserAchievement>().HasOne(x => x.Achievement).WithMany(x => x.Users)
            .HasForeignKey(x => x.AchievementId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Recommendation>().HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Recommendation>().HasOne(x => x.Course).WithMany()
            .HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.SetNull);
        builder.Entity<AiAnalysis>().HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AiAnalysis>().HasOne(x => x.TestAttempt).WithMany()
            .HasForeignKey(x => x.TestAttemptId).OnDelete(DeleteBehavior.SetNull);

        // Phase 03: AI. Enum-дар int ретінде; кэш/қайталанудан қорғаныс DB деңгейінде (partial UNIQUE).
        builder.Entity<Recommendation>().HasOne(x => x.Resource).WithMany()
            .HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.SetNull);
        builder.Entity<Recommendation>().HasIndex(x => new { x.UserId, x.Status });
        builder.Entity<Recommendation>().HasIndex(x => new { x.UserId, x.InputHash });
        builder.Entity<AiAnalysis>().HasIndex(x => new { x.UserId, x.TestAttemptId });
        // Бір кэш кілтіне бір белсенді (Pending) немесе дайын (Completed) талдау: параллель сұраныс екінші генерацияны бастай алмайды.
        builder.Entity<AiAnalysis>().HasIndex(x => new { x.UserId, x.TestAttemptId, x.InputHash }).IsUnique()
            .HasFilter("\"Status\" IN (0, 1)").HasDatabaseName("UX_AiAnalyses_ActiveCacheKey");
        builder.Entity<AiConversation>().HasIndex(x => new { x.UserId, x.LastMessageAt });
        builder.Entity<AiConversation>().HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AiMessage>().HasIndex(x => new { x.ConversationId, x.CreatedAt });
        builder.Entity<AiMessage>().HasOne(x => x.Conversation).WithMany(x => x.Messages)
            .HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<AiUsageLog>().HasIndex(x => new { x.UserId, x.StartedAt });
        builder.Entity<AiUsageLog>().HasIndex(x => new { x.Status, x.StartedAt });
        builder.Entity<AiUsageLog>().HasIndex(x => x.StartedAt);
        builder.Entity<AiUsageLog>().HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AiStudyPlan>().HasIndex(x => new { x.UserId, x.CourseId, x.IsActive });
        builder.Entity<AiStudyPlan>().HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AiStudyPlan>().HasOne(x => x.Course).WithMany()
            .HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AiStudyPlanItem>().HasIndex(x => new { x.StudyPlanId, x.Day }).IsUnique();
        builder.Entity<AiStudyPlanItem>().HasOne(x => x.StudyPlan).WithMany(x => x.Items)
            .HasForeignKey(x => x.StudyPlanId).OnDelete(DeleteBehavior.Cascade);

        builder.Entity<AnalyticsEvent>().HasIndex(x => x.EventKey).IsUnique();
        builder.Entity<AnalyticsEvent>().HasIndex(x => new { x.UserId, x.OccurredAt });
        builder.Entity<AnalyticsEvent>().HasIndex(x => new { x.EventType, x.OccurredAt });
        builder.Entity<AnalyticsEvent>().HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);

        foreach (var property in builder.Model.GetEntityTypes()
                     .SelectMany(x => x.GetProperties())
                     .Where(x => x.ClrType == typeof(decimal) || x.ClrType == typeof(decimal?)))
        {
            property.SetPrecision(7);
            property.SetScale(2);
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // XP ledger immutable: марапатты өзгертуге немесе жоюға болмайды (тек жаңа жазба қосылады).
        if (ChangeTracker.Entries<XpEvent>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("XP ledger жазбаларын өзгертуге немесе жоюға болмайды.");

        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
                entry.Entity.CreatedAt = now;
            else if (entry.State == EntityState.Modified)
                entry.Entity.UpdatedAt = now;
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
