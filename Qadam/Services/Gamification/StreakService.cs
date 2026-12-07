using Microsoft.EntityFrameworkCore;
using Qadam.Data;

namespace Qadam.Services.Gamification;

public sealed record ActivityDay(DateOnly Date, int Actions);

public sealed record StreakInfo(int Current, int Longest, DateOnly? LastActiveDate, int ActiveDays, IReadOnlyList<ActivityDay> Last7Days, DateOnly Today, string TimeZoneLabel)
{
    public static StreakInfo Empty(DateOnly today, string zone) =>
        new(0, 0, null, 0, Enumerable.Range(0, 7).Select(i => new ActivityDay(today.AddDays(i - 6), 0)).ToList(), today, zone);
}

public interface IStreakService
{
    Task<StreakInfo> GetAsync(string studentId, CancellationToken cancellationToken = default);
    /// <summary>Студенттің белсенді оқу күндері (жергілікті күн → әрекет саны).</summary>
    Task<IReadOnlyDictionary<DateOnly, int>> GetActivityDaysAsync(string studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Streak тек сақталған оқу әрекеттерінен есептеледі: материалды аяқтау, тестті тапсыру (completed attempt), тапсырма жіберу.
/// Login, бет ашу, қайталанған оқиға саналмайды (unique жазбалар). Бір күндегі бірнеше әрекет — бір күн.
/// </summary>
public sealed class StreakService(ApplicationDbContext db, LearningClock clock) : IStreakService
{
    public async Task<IReadOnlyDictionary<DateOnly, int>> GetActivityDaysAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var stamps = new List<DateTime>();
        stamps.AddRange(await db.ResourceProgress.AsNoTracking().Where(x => x.StudentId == studentId).Select(x => x.CompletedAt).ToListAsync(cancellationToken));
        stamps.AddRange(await db.TestAttempts.AsNoTracking().Where(x => x.StudentId == studentId && x.IsCompleted && x.SubmittedAt != null).Select(x => x.SubmittedAt!.Value).ToListAsync(cancellationToken));
        stamps.AddRange(await db.Submissions.AsNoTracking().Where(x => x.StudentId == studentId).Select(x => x.SubmittedAt).ToListAsync(cancellationToken));
        return stamps.GroupBy(clock.ToLocalDate).ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<StreakInfo> GetAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var days = await GetActivityDaysAsync(studentId, cancellationToken);
        var today = clock.Today;
        if (days.Count == 0) return StreakInfo.Empty(today, clock.ZoneLabel);
        var (current, longest) = Compute(days.Keys, today);
        var last7 = Enumerable.Range(0, 7).Select(i => today.AddDays(i - 6)).Select(d => new ActivityDay(d, days.GetValueOrDefault(d))).ToList();
        return new StreakInfo(current, longest, days.Keys.Max(), days.Count, last7, today, clock.ZoneLabel);
    }

    /// <summary>
    /// Current: бүгін белсенді болса бүгіннен, әйтпесе кеше белсенді болса кешеден артқа қарай қатарынан күндер саны
    /// (кешегі streak бүгін күн біткенше сақталады); әйтпесе 0. Longest: тарихтағы ең ұзын қатар.
    /// </summary>
    public static (int Current, int Longest) Compute(IEnumerable<DateOnly> activeDays, DateOnly today)
    {
        var set = activeDays.ToHashSet();
        if (set.Count == 0) return (0, 0);
        var longest = 0;
        foreach (var day in set)
        {
            if (set.Contains(day.AddDays(-1))) continue; // қатардың басы емес
            var length = 1;
            while (set.Contains(day.AddDays(length))) length++;
            longest = Math.Max(longest, length);
        }
        var anchor = set.Contains(today) ? today : set.Contains(today.AddDays(-1)) ? today.AddDays(-1) : (DateOnly?)null;
        var current = 0;
        if (anchor is { } start)
            while (set.Contains(start.AddDays(-current))) current++;
        return (current, longest);
    }
}
