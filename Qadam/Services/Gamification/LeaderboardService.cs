using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Common;
using Qadam.Options;

namespace Qadam.Services.Gamification;

public enum LeaderboardScope { AllTime, Week, Course }

public sealed record LeaderboardRow(int Rank, string UserId, string DisplayName, string Initials, int Level, int Xp, bool IsCurrentUser);

public sealed record LeaderboardCourseOption(int Id, string Title);

public sealed record LeaderboardResult(
    LeaderboardScope Scope,
    int? CourseId,
    IReadOnlyList<LeaderboardRow> Rows,
    int Participants,
    int Page,
    int PageCount,
    LeaderboardRow? Current,
    bool CurrentUserOptedIn,
    IReadOnlyList<LeaderboardCourseOption> Courses,
    DateTime? WeekStartUtc);

public interface ILeaderboardService
{
    Task<LeaderboardResult> GetAsync(LeaderboardScope scope, int? courseId, int page, string currentUserId, CancellationToken cancellationToken = default);
    Task<LeaderboardRow?> GetPositionAsync(string userId, LeaderboardScope scope, int? courseId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Рейтинг тек XpEvent ledger-інен. Қатысушылар: рейтингке өз еркімен қосылған (LeaderboardOptIn), белсенді (IsActive),
/// Student рөліндегі пайдаланушылар. Email/телефон шығарылмайды. Тең XP: ертерек жеткен (соңғы XP уақыты ерте) жоғары,
/// содан кейін UserId (тұрақты). XP агрегаты SQL-де (GROUP BY), рейтинг реті жадта — қатысушылар санына пропорционал.
/// </summary>
public sealed class LeaderboardService(ApplicationDbContext db, IOptions<GamificationOptions> options, LearningClock clock) : ILeaderboardService
{
    private sealed record Ranked(string UserId, int Xp, DateTime LastAt);

    public async Task<LeaderboardResult> GetAsync(LeaderboardScope scope, int? courseId, int page, string currentUserId, CancellationToken cancellationToken = default)
    {
        var courses = await db.Enrollments.AsNoTracking()
            .Where(x => x.StudentId == currentUserId && x.Course.Status == PublicationStatus.Published)
            .OrderBy(x => x.Course.Title).Select(x => new LeaderboardCourseOption(x.CourseId, x.Course.Title)).ToListAsync(cancellationToken);
        if (scope == LeaderboardScope.Course)
        {
            // Курс рейтингін тек сол курсқа тіркелген студент көре алады.
            if (courseId is null || courses.All(x => x.Id != courseId)) courseId = courses.FirstOrDefault()?.Id;
            if (courseId is null) scope = LeaderboardScope.AllTime;
        }
        else courseId = null;

        var ranked = await RankAsync(scope, courseId, cancellationToken);
        var size = options.Value.LeaderboardPageSize;
        var pageCount = Math.Max(1, (int)Math.Ceiling(ranked.Count / (double)size));
        page = Math.Clamp(page, 1, pageCount);
        var pageItems = ranked.Skip((page - 1) * size).Take(size).ToList();
        var currentIndex = ranked.FindIndex(x => x.UserId == currentUserId);
        var needed = pageItems.Select(x => x.UserId).ToList();
        if (currentIndex >= 0) needed.Add(currentUserId);
        var info = await LoadInfoAsync(needed, cancellationToken);

        LeaderboardRow Row(Ranked r, int index) => new(index + 1, r.UserId, info[r.UserId].Name, Initials(info[r.UserId].Name),
            LevelInfo.From(info[r.UserId].TotalXp, options.Value.XpPerLevel).Level, r.Xp, r.UserId == currentUserId);

        var optedIn = await db.UserProfiles.AnyAsync(x => x.UserId == currentUserId && x.LeaderboardOptIn, cancellationToken);
        return new LeaderboardResult(scope, courseId,
            pageItems.Select((r, i) => Row(r, (page - 1) * size + i)).ToList(),
            ranked.Count, page, pageCount,
            currentIndex >= 0 ? Row(ranked[currentIndex], currentIndex) : null,
            optedIn, courses,
            scope == LeaderboardScope.Week ? clock.StartOfWeekUtc() : null);
    }

    public async Task<LeaderboardRow?> GetPositionAsync(string userId, LeaderboardScope scope, int? courseId, CancellationToken cancellationToken = default)
    {
        var ranked = await RankAsync(scope, courseId, cancellationToken);
        var index = ranked.FindIndex(x => x.UserId == userId);
        if (index < 0) return null;
        var info = await LoadInfoAsync([userId], cancellationToken);
        return new LeaderboardRow(index + 1, userId, info[userId].Name, Initials(info[userId].Name), LevelInfo.From(info[userId].TotalXp, options.Value.XpPerLevel).Level, ranked[index].Xp, true);
    }

    private async Task<List<Ranked>> RankAsync(LeaderboardScope scope, int? courseId, CancellationToken cancellationToken)
    {
        var studentRoleIds = db.Roles.Where(r => r.Name == Roles.Student).Select(r => r.Id);
        var eligible = db.UserProfiles.Where(p => p.LeaderboardOptIn && p.User.IsActive
                                                  && db.UserRoles.Any(ur => ur.UserId == p.UserId && studentRoleIds.Contains(ur.RoleId)))
            .Select(p => p.UserId);
        var events = db.XpEvents.Where(x => eligible.Contains(x.UserId));
        if (scope == LeaderboardScope.Week)
        {
            var start = clock.StartOfWeekUtc();
            events = events.Where(x => x.OccurredAt >= start);
        }
        else if (scope == LeaderboardScope.Course && courseId is { } cid)
        {
            // Тек сол курстың XP-і және тек курсқа заңды тіркелген студенттер.
            events = events.Where(x => x.CourseId == cid && db.Enrollments.Any(e => e.CourseId == cid && e.StudentId == x.UserId));
        }
        var grouped = await events.GroupBy(x => x.UserId)
            .Select(g => new { UserId = g.Key, Xp = g.Sum(x => x.Points), LastAt = g.Max(x => x.OccurredAt) })
            .ToListAsync(cancellationToken);
        return grouped.Where(x => x.Xp > 0)
            .Select(x => new Ranked(x.UserId, x.Xp, x.LastAt))
            .OrderByDescending(x => x.Xp).ThenBy(x => x.LastAt).ThenBy(x => x.UserId, StringComparer.Ordinal)
            .ToList();
    }

    private async Task<Dictionary<string, (string Name, int TotalXp)>> LoadInfoAsync(IReadOnlyCollection<string> userIds, CancellationToken cancellationToken)
    {
        var ids = userIds.Distinct().ToList();
        var names = await db.Users.Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName, Alias = db.UserProfiles.Where(p => p.UserId == u.Id).Select(p => p.LeaderboardAlias).FirstOrDefault() })
            .ToListAsync(cancellationToken);
        var totals = await db.XpEvents.Where(x => ids.Contains(x.UserId)).GroupBy(x => x.UserId)
            .Select(g => new { UserId = g.Key, Xp = g.Sum(x => x.Points) }).ToDictionaryAsync(x => x.UserId, x => x.Xp, cancellationToken);
        return names.ToDictionary(x => x.Id, x => (PublicName(x.Alias, x.FullName), totals.GetValueOrDefault(x.Id)));
    }

    /// <summary>Рейтингтегі атау: бүркеншік ат, әйтпесе "Аты Т." (тегінің тек бас әрпі). Email ешқашан көрсетілмейді.</summary>
    public static string PublicName(string? alias, string fullName)
    {
        if (!string.IsNullOrWhiteSpace(alias)) return alias.Trim();
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return "Студент";
        if (parts[0].Contains('@')) return "Студент";
        return parts.Length == 1 ? parts[0] : $"{parts[0]} {char.ToUpperInvariant(parts[^1][0])}.";
    }

    public static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "?" : string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }
}
