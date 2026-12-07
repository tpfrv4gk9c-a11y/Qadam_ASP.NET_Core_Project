using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Models.Gamification;
using Qadam.Options;

namespace Qadam.Services.Gamification;

/// <summary>Жетістік шарттарын тексеруге арналған студент көрсеткіштері (барлығы сақталған деректерден).</summary>
public sealed record AchievementMetrics(int Lessons, int TestsPassed, int PerfectScores, int AssignmentsPassed, int Courses, int TotalXp, int Level, int LongestStreak)
{
    public int ValueFor(string category) => category switch
    {
        AchievementMetric.Lessons => Lessons,
        AchievementMetric.Tests => TestsPassed,
        AchievementMetric.PerfectScore => PerfectScores,
        AchievementMetric.Assignments => AssignmentsPassed,
        AchievementMetric.Courses => Courses,
        AchievementMetric.Xp => TotalXp,
        AchievementMetric.Level => Level,
        AchievementMetric.Streak => LongestStreak,
        _ => 0
    };
}

public sealed record AchievementStatus(Achievement Definition, bool Unlocked, DateTime? UnlockedAt, int Current)
{
    public int Threshold => Math.Max(1, Definition.Threshold);
    public int ProgressPercent => Unlocked ? 100 : (int)Math.Min(99, Math.Floor(Math.Min(Current, Threshold) * 100m / Threshold));
}

public interface IAchievementService
{
    /// <summary>Шарттары орындалған, әлі ашылмаған жетістіктерді ашады. Қайталанған/параллель шақыру екінші рет бермейді.</summary>
    Task<IReadOnlyList<Achievement>> EvaluateAsync(string studentId, CancellationToken cancellationToken = default);
    Task<AchievementMetrics> GetMetricsAsync(string studentId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AchievementStatus>> GetStatusesAsync(string studentId, CancellationToken cancellationToken = default);
    /// <summary>Әлі көрсетілмеген (SeenAt = null) жетістіктерді қайтарып, көрілді деп белгілейді — toast бір рет қана шығады.</summary>
    Task<IReadOnlyList<Achievement>> TakeUnseenAsync(string studentId, CancellationToken cancellationToken = default);
}

public sealed class AchievementService(ApplicationDbContext db, IOptions<GamificationOptions> options, IStreakService streaks, LearningClock clock) : IAchievementService
{
    public static AchievementService CreateDefault(ApplicationDbContext db)
    {
        var clock = LearningClock.CreateDefault();
        return new AchievementService(db, Microsoft.Extensions.Options.Options.Create(new GamificationOptions()), new StreakService(db, clock), clock);
    }

    public async Task<AchievementMetrics> GetMetricsAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var threshold = options.Value.AssignmentPassThresholdPercent;
        var totalXp = await db.XpEvents.Where(x => x.UserId == studentId).SumAsync(x => (int?)x.Points, cancellationToken) ?? 0;
        var attempts = db.TestAttempts.Where(x => x.StudentId == studentId && x.IsCompleted);
        var streak = await streaks.GetAsync(studentId, cancellationToken);
        return new AchievementMetrics(
            Lessons: await db.ResourceProgress.CountAsync(x => x.StudentId == studentId, cancellationToken),
            TestsPassed: await attempts.Where(x => x.Passed).Select(x => x.TestId).Distinct().CountAsync(cancellationToken),
            // decimal салыстыруы SQLite-та аударылмайды, сондықтан 100% = EarnedPoints == MaximumPoints (int).
            PerfectScores: await attempts.CountAsync(x => x.MaximumPoints > 0 && x.EarnedPoints == x.MaximumPoints, cancellationToken),
            AssignmentsPassed: await db.Submissions.Where(x => x.StudentId == studentId && x.Status == SubmissionStatus.Graded && x.Score != null && x.Score * 100 >= threshold * x.Assignment.MaxScore)
                .Select(x => x.AssignmentId).Distinct().CountAsync(cancellationToken),
            Courses: await db.CourseCompletions.CountAsync(x => x.StudentId == studentId, cancellationToken),
            TotalXp: totalXp,
            Level: LevelInfo.From(totalXp, options.Value.XpPerLevel).Level,
            LongestStreak: streak.Longest);
    }

    public async Task<IReadOnlyList<Achievement>> EvaluateAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var definitions = await db.Achievements.AsNoTracking().Where(x => x.IsActive).ToListAsync(cancellationToken);
        if (definitions.Count == 0) return [];
        var unlocked = (await db.UserAchievements.Where(x => x.UserId == studentId).Select(x => x.AchievementId).ToListAsync(cancellationToken)).ToHashSet();
        var candidates = definitions.Where(x => !unlocked.Contains(x.Id)).ToList();
        if (candidates.Count == 0) return [];

        var metrics = await GetMetricsAsync(studentId, cancellationToken);
        var earned = candidates.Where(x => metrics.ValueFor(x.Category) >= Math.Max(1, x.Threshold)).OrderBy(x => x.SortOrder).ToList();
        if (earned.Count == 0) return [];

        var now = clock.UtcNow;
        var awarded = new List<Achievement>();
        // Әр жетістік бөлек сақталады: параллель сұраныс UNIQUE(UserId, AchievementId) бұзса, тек сол жетістік өткізіледі.
        foreach (var achievement in earned)
        {
            var entity = new UserAchievement { UserId = studentId, AchievementId = achievement.Id, AwardedAt = now };
            db.UserAchievements.Add(entity);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                awarded.Add(achievement);
            }
            catch (DbUpdateException)
            {
                db.Entry(entity).State = EntityState.Detached;
            }
        }
        return awarded;
    }

    public async Task<IReadOnlyList<AchievementStatus>> GetStatusesAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var definitions = await db.Achievements.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.SortOrder).ToListAsync(cancellationToken);
        var unlocked = await db.UserAchievements.AsNoTracking().Where(x => x.UserId == studentId)
            .ToDictionaryAsync(x => x.AchievementId, x => x.AwardedAt, cancellationToken);
        var metrics = await GetMetricsAsync(studentId, cancellationToken);
        return definitions.Select(d => new AchievementStatus(d, unlocked.ContainsKey(d.Id), unlocked.TryGetValue(d.Id, out var at) ? at : null, metrics.ValueFor(d.Category))).ToList();
    }

    public async Task<IReadOnlyList<Achievement>> TakeUnseenAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var unseen = await db.UserAchievements.AsNoTracking().Include(x => x.Achievement)
            .Where(x => x.UserId == studentId && x.SeenAt == null).OrderBy(x => x.AwardedAt).ToListAsync(cancellationToken);
        if (unseen.Count == 0) return [];
        var now = clock.UtcNow;
        var shown = new List<Achievement>();
        // Шартты UPDATE: екі қойынды бір уақытта ашылса да хабарлама тек біреуінде, бір рет көрсетіледі.
        foreach (var item in unseen)
        {
            var claimed = await db.UserAchievements.Where(x => x.Id == item.Id && x.SeenAt == null)
                .ExecuteUpdateAsync(x => x.SetProperty(u => u.SeenAt, now), cancellationToken);
            if (claimed == 1) shown.Add(item.Achievement);
        }
        return shown;
    }
}
