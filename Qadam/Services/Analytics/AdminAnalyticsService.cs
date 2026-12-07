using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Services.Gamification;

namespace Qadam.Services.Analytics;

public sealed record PopularAchievement(string Code, string Name, string IconKey, int Students);

public sealed record LearningActionRow(DateTime At, string StudentName, string Kind, string Title, string CourseTitle);

public sealed record AdminAnalytics(
    int ActiveStudents30Days,
    int LessonsCompleted,
    int CompletedAttempts,
    int CourseCompletions,
    int TotalXp,
    int XpEvents,
    int UnlockedAchievements,
    int LeaderboardParticipants,
    IReadOnlyList<PopularAchievement> PopularAchievements,
    IReadOnlyList<LearningActionRow> RecentActions,
    ChartData Trend);

public interface IAdminAnalyticsService
{
    Task<AdminAnalytics> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>Admin үшін платформа деңгейіндегі read-only жиынтық. XP-ті қолмен өзгерту мүмкіндігі әдейі жоқ.</summary>
public sealed class AdminAnalyticsService(ApplicationDbContext db, LearningClock clock) : IAdminAnalyticsService
{
    public async Task<AdminAnalytics> GetAsync(CancellationToken cancellationToken = default)
    {
        var today = clock.Today;
        var from = today.AddDays(-29);
        var fromUtc = clock.StartOfDayUtc(from);

        var progress = await db.ResourceProgress.AsNoTracking().Where(x => x.CompletedAt >= fromUtc).Select(x => new { x.StudentId, At = x.CompletedAt }).ToListAsync(cancellationToken);
        var attempts = await db.TestAttempts.AsNoTracking().Where(x => x.IsCompleted && x.SubmittedAt >= fromUtc).Select(x => new { x.StudentId, At = x.SubmittedAt!.Value }).ToListAsync(cancellationToken);
        var submissions = await db.Submissions.AsNoTracking().Where(x => x.SubmittedAt >= fromUtc).Select(x => new { x.StudentId, At = x.SubmittedAt }).ToListAsync(cancellationToken);
        var actions = progress.Concat(attempts).Concat(submissions).ToList();
        var perDay = actions.GroupBy(x => clock.ToLocalDate(x.At)).ToDictionary(g => g.Key, g => g.Count());
        var days = Enumerable.Range(0, 30).Select(from.AddDays).ToList();

        var popular = await db.UserAchievements.AsNoTracking()
            .GroupBy(x => new { x.Achievement.Code, x.Achievement.Name, x.Achievement.IconKey })
            .Select(g => new { g.Key.Code, g.Key.Name, g.Key.IconKey, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Code).Take(5).ToListAsync(cancellationToken);

        var recent = new List<LearningActionRow>();
        recent.AddRange(await db.ResourceProgress.AsNoTracking().OrderByDescending(x => x.CompletedAt).Take(10)
            .Select(x => new LearningActionRow(x.CompletedAt, x.Student.FullName, "Материал аяқталды", x.Resource.Title, x.Resource.Topic.Course.Title)).ToListAsync(cancellationToken));
        recent.AddRange(await db.TestAttempts.AsNoTracking().Where(x => x.IsCompleted).OrderByDescending(x => x.SubmittedAt).Take(10)
            .Select(x => new LearningActionRow(x.SubmittedAt!.Value, x.Student.FullName, x.Passed ? "Тест өтті" : "Тест өтпеді", x.TestTitleSnapshot, x.Test.Course.Title)).ToListAsync(cancellationToken));
        recent.AddRange(await db.Submissions.AsNoTracking().OrderByDescending(x => x.SubmittedAt).Take(10)
            .Select(x => new LearningActionRow(x.SubmittedAt, x.Student.FullName, "Тапсырма жіберілді", x.Assignment.Title, x.Assignment.Course.Title)).ToListAsync(cancellationToken));

        return new AdminAnalytics(
            actions.Select(x => x.StudentId).Distinct().Count(),
            await db.ResourceProgress.CountAsync(cancellationToken),
            await db.TestAttempts.CountAsync(x => x.IsCompleted, cancellationToken),
            await db.CourseCompletions.CountAsync(cancellationToken),
            await db.XpEvents.SumAsync(x => (int?)x.Points, cancellationToken) ?? 0,
            await db.XpEvents.CountAsync(cancellationToken),
            await db.UserAchievements.CountAsync(cancellationToken),
            await db.UserProfiles.CountAsync(x => x.LeaderboardOptIn, cancellationToken),
            popular.Select(x => new PopularAchievement(x.Code, x.Name, x.IconKey, x.Count)).ToList(),
            recent.OrderByDescending(x => x.At).Take(15).ToList(),
            new ChartData("line", days.Select(d => d.ToString("dd.MM")).ToList(),
                [new ChartSeries("Оқу әрекеттері", days.Select(d => (double)perDay.GetValueOrDefault(d)).ToList())], "Платформадағы оқу әрекеттері (30 күн)"));
    }
}
