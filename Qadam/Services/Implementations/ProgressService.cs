using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Services.Common;
using Qadam.Services.Gamification;
using Qadam.Services.Interfaces;

namespace Qadam.Services.Implementations;

/// <summary>
/// Материалды аяқтау: ResourceProgress + AnalyticsEvent + XP (10) + курс аяқталса CourseCompletion және XP (50) —
/// барлығы бір транзакцияда (SQLite BEGIN IMMEDIATE жазушыларды реттейді). Жетістіктер commit-тен кейін бағаланады.
/// </summary>
public sealed class ProgressService(ApplicationDbContext db, IAnalyticsService analytics, IXpLedger? xpLedger = null, IAchievementService? achievementService = null) : IProgressService
{
    private readonly IXpLedger _xp = xpLedger ?? XpLedger.CreateDefault(db);
    private readonly IAchievementService _achievements = achievementService ?? AchievementService.CreateDefault(db);

    public async Task<bool> CompleteResourceAsync(int resourceId, string studentId, CancellationToken cancellationToken = default)
    {
        var resource = await db.Resources.AsNoTracking()
            .Where(x => x.Id == resourceId
                        && x.Status == PublicationStatus.Published
                        && x.Topic.Status == PublicationStatus.Published
                        && x.Topic.Course.Status == PublicationStatus.Published)
            .Select(x => new { x.Id, x.Topic.CourseId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw BusinessRule.Violation("Материал табылмады.");

        var enrolled = await db.Enrollments.AnyAsync(x => x.StudentId == studentId && x.CourseId == resource.CourseId, cancellationToken);
        if (!enrolled) throw new UnauthorizedAccessException("Курсқа тіркелу қажет.");
        if (await db.ResourceProgress.AnyAsync(x => x.StudentId == studentId && x.ResourceId == resourceId, cancellationToken)) return false;

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            // Транзакция ішінде қайта тексеру: double-click / параллель tab.
            if (await db.ResourceProgress.AnyAsync(x => x.StudentId == studentId && x.ResourceId == resourceId, cancellationToken)) return false;
            var now = DateTime.UtcNow;
            db.ResourceProgress.Add(new ResourceProgress { ResourceId = resourceId, StudentId = studentId, CompletedAt = now });
            await analytics.StageAsync(AnalyticsEventKeys.ResourceCompleted(studentId, resourceId), studentId, AnalyticsEventTypes.ResourceCompleted,
                "Resource", resourceId.ToString(), new { courseId = resource.CourseId }, cancellationToken);
            await _xp.StageAwardAsync(XpRuleCodes.ResourceCompleted, studentId, resourceId, resource.CourseId, now, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            // Курс аяқталуы сақталған прогресс бойынша тексеріледі (сол транзакцияда).
            if (await _xp.StageCourseCompletionIfReachedAsync(studentId, resource.CourseId, now, cancellationToken))
                await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (await db.ResourceProgress.AnyAsync(x => x.StudentId == studentId && x.ResourceId == resourceId, cancellationToken)) return false;
            throw;
        }

        await GamificationHooks.EvaluateQuietlyAsync(_achievements, studentId, cancellationToken);
        return true;
    }

    public async Task<decimal> GetCourseProgressAsync(int courseId, string studentId, CancellationToken cancellationToken = default)
    {
        var required = db.Resources.Where(x => x.Topic.CourseId == courseId && x.IsRequired
                                               && x.Status == PublicationStatus.Published
                                               && x.Topic.Status == PublicationStatus.Published);
        var total = await required.CountAsync(cancellationToken);
        if (total == 0) return 0;
        var completed = await required.CountAsync(x => x.ProgressRecords.Any(p => p.StudentId == studentId), cancellationToken);
        return Math.Round(completed * 100m / total, 2);
    }

    public async Task<IReadOnlyDictionary<int, decimal>> GetCoursesProgressAsync(IReadOnlyCollection<int> courseIds, string studentId, CancellationToken cancellationToken = default)
    {
        var rows = await db.Resources.AsNoTracking()
            .Where(x => courseIds.Contains(x.Topic.CourseId) && x.IsRequired
                        && x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published)
            .GroupBy(x => x.Topic.CourseId)
            .Select(g => new { CourseId = g.Key, Total = g.Count(), Done = g.Count(r => r.ProgressRecords.Any(p => p.StudentId == studentId)) })
            .ToListAsync(cancellationToken);
        var result = courseIds.ToDictionary(x => x, _ => 0m);
        foreach (var row in rows) result[row.CourseId] = row.Total == 0 ? 0 : Math.Round(row.Done * 100m / row.Total, 2);
        return result;
    }
}
