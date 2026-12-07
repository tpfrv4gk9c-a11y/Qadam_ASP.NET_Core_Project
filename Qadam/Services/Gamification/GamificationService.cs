using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Options;

namespace Qadam.Services.Gamification;

public sealed record XpHistoryItem(int Id, int Points, string RuleCode, string SourceType, string SourceId, int? CourseId, string? CourseTitle, string? SourceTitle, DateTime OccurredAt)
{
    public string Reason => XpRuleCodes.ToDisplay(RuleCode);
}

public sealed record XpHistoryFilter(string? Type, DateOnly? From, DateOnly? To, int Page = 1);

public sealed record XpHistoryPage(IReadOnlyList<XpHistoryItem> Items, int Total, int Page, int PageCount, int FilteredXp, XpHistoryFilter Filter);

public sealed record GamificationSummary(
    LevelInfo Level,
    int WeeklyXp,
    StreakInfo Streak,
    int AchievementsUnlocked,
    int AchievementsTotal,
    IReadOnlyList<XpHistoryItem> RecentXp,
    IReadOnlyList<AchievementStatus> RecentAchievements,
    AchievementStatus? NextAchievement,
    LeaderboardRow? AllTimeRank,
    bool LeaderboardOptIn);

public interface IGamificationService
{
    Task<int> GetTotalXpAsync(string studentId, CancellationToken cancellationToken = default);
    Task<LevelInfo> GetLevelAsync(string studentId, CancellationToken cancellationToken = default);
    Task<GamificationSummary> GetSummaryAsync(string studentId, CancellationToken cancellationToken = default);
    Task<XpHistoryPage> GetHistoryAsync(string studentId, XpHistoryFilter filter, CancellationToken cancellationToken = default);

    /// <summary>
    /// Жаңа деңгей туралы хабарламаны бір рет көрсету үшін: UserProfile.AcknowledgedLevel &lt; level болса, шартты UPDATE
    /// арқылы жаңартып true қайтарады (екі қойындыда қайталанбайды). Деңгей өзі сақталмайды — ledger-ден есептеледі.
    /// </summary>
    Task<bool> TryAcknowledgeLevelAsync(string studentId, int level, CancellationToken cancellationToken = default);

    /// <summary>Leaderboard-қа қатысу (әдепкі өшірулі) және көпшілікке көрінетін бүркеншік атау. Тек ағымдағы пайдаланушы.</summary>
    Task SetLeaderboardPreferenceAsync(string userId, bool optIn, string? alias, CancellationToken cancellationToken = default);
}

/// <summary>Студенттің геймификация көрсеткіштері — тек оның өз ledger-і мен оқу деректерінен (studentId әрқашан authenticated identity-ден).</summary>
public sealed class GamificationService(
    ApplicationDbContext db,
    IOptions<GamificationOptions> options,
    IStreakService streaks,
    IAchievementService achievements,
    ILeaderboardService leaderboard,
    LearningClock clock) : IGamificationService
{
    public const int HistoryPageSize = 20;

    public async Task<int> GetTotalXpAsync(string studentId, CancellationToken cancellationToken = default) =>
        await db.XpEvents.Where(x => x.UserId == studentId).SumAsync(x => (int?)x.Points, cancellationToken) ?? 0;

    public async Task<LevelInfo> GetLevelAsync(string studentId, CancellationToken cancellationToken = default) =>
        LevelInfo.From(await GetTotalXpAsync(studentId, cancellationToken), options.Value.XpPerLevel);

    public async Task<GamificationSummary> GetSummaryAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var level = await GetLevelAsync(studentId, cancellationToken);
        var weekStart = clock.StartOfWeekUtc();
        var weekly = await db.XpEvents.Where(x => x.UserId == studentId && x.OccurredAt >= weekStart).SumAsync(x => (int?)x.Points, cancellationToken) ?? 0;
        var statuses = await achievements.GetStatusesAsync(studentId, cancellationToken);
        var recentXp = await ProjectAsync(db.XpEvents.AsNoTracking().Where(x => x.UserId == studentId).OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Take(6), cancellationToken);
        var optIn = await db.UserProfiles.Where(x => x.UserId == studentId).Select(x => x.LeaderboardOptIn).FirstOrDefaultAsync(cancellationToken);
        return new GamificationSummary(
            level,
            weekly,
            await streaks.GetAsync(studentId, cancellationToken),
            statuses.Count(x => x.Unlocked),
            statuses.Count,
            recentXp,
            statuses.Where(x => x.Unlocked).OrderByDescending(x => x.UnlockedAt).Take(3).ToList(),
            statuses.Where(x => !x.Unlocked).OrderByDescending(x => x.ProgressPercent).ThenBy(x => x.Definition.SortOrder).FirstOrDefault(),
            optIn ? await leaderboard.GetPositionAsync(studentId, LeaderboardScope.AllTime, null, cancellationToken) : null,
            optIn);
    }

    public async Task<XpHistoryPage> GetHistoryAsync(string studentId, XpHistoryFilter filter, CancellationToken cancellationToken = default)
    {
        var query = db.XpEvents.AsNoTracking().Where(x => x.UserId == studentId);
        var rule = filter.Type switch
        {
            "resource" => XpRuleCodes.ResourceCompleted,
            "test" => XpRuleCodes.TestFirstPass,
            "assignment" => XpRuleCodes.AssignmentPassed,
            "course" => XpRuleCodes.CourseCompleted,
            _ => null
        };
        if (rule is not null) query = query.Where(x => x.RuleCode == rule);
        // Күн сүзгісі XpEvent.OccurredAt (оқу әрекетінің уақыты) бойынша, күн шекарасы — конфигурацияланған уақыт белдеуі.
        if (filter.From is { } from) { var fromUtc = clock.StartOfDayUtc(from); query = query.Where(x => x.OccurredAt >= fromUtc); }
        if (filter.To is { } to) { var toUtc = clock.StartOfDayUtc(to.AddDays(1)); query = query.Where(x => x.OccurredAt < toUtc); }

        var total = await query.CountAsync(cancellationToken);
        var filteredXp = await query.SumAsync(x => (int?)x.Points, cancellationToken) ?? 0;
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)HistoryPageSize));
        var page = Math.Clamp(filter.Page, 1, pageCount);
        var items = await ProjectAsync(query.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Skip((page - 1) * HistoryPageSize).Take(HistoryPageSize), cancellationToken);
        return new XpHistoryPage(items, total, page, pageCount, filteredXp, filter with { Page = page, Type = rule is null ? null : filter.Type });
    }

    /// <summary>Ledger жолдарына курс пен дереккөз атауларын қосады (әр түр үшін бір batch сұраныс).</summary>
    private async Task<IReadOnlyList<XpHistoryItem>> ProjectAsync(IQueryable<Models.Gamification.XpEvent> query, CancellationToken cancellationToken)
    {
        var rows = await query.Select(x => new { x.Id, x.Points, x.RuleCode, x.SourceType, x.SourceId, x.CourseId, CourseTitle = x.Course != null ? x.Course.Title : null, x.OccurredAt }).ToListAsync(cancellationToken);
        List<int> Ids(string type) => rows.Where(r => r.SourceType == type && int.TryParse(r.SourceId, out _)).Select(r => int.Parse(r.SourceId)).Distinct().ToList();
        var resourceIds = Ids("Resource"); var testIds = Ids("Test"); var assignmentIds = Ids("Assignment");
        var resources = resourceIds.Count == 0 ? new Dictionary<int, string>() : await db.Resources.Where(x => resourceIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Title, cancellationToken);
        var tests = testIds.Count == 0 ? new Dictionary<int, string>() : await db.Tests.Where(x => testIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Title, cancellationToken);
        var assignments = assignmentIds.Count == 0 ? new Dictionary<int, string>() : await db.Assignments.Where(x => assignmentIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Title, cancellationToken);
        return rows.Select(r =>
        {
            var id = int.TryParse(r.SourceId, out var parsed) ? parsed : 0;
            var title = r.SourceType switch
            {
                "Resource" => resources.GetValueOrDefault(id),
                "Test" => tests.GetValueOrDefault(id),
                "Assignment" => assignments.GetValueOrDefault(id),
                "Course" => r.CourseTitle,
                _ => null
            };
            return new XpHistoryItem(r.Id, r.Points, r.RuleCode, r.SourceType, r.SourceId, r.CourseId, r.CourseTitle, title, r.OccurredAt);
        }).ToList();
    }

    public async Task<bool> TryAcknowledgeLevelAsync(string studentId, int level, CancellationToken cancellationToken = default) =>
        await db.UserProfiles.Where(x => x.UserId == studentId && x.AcknowledgedLevel < level)
            .ExecuteUpdateAsync(x => x.SetProperty(p => p.AcknowledgedLevel, level), cancellationToken) == 1;

    public async Task SetLeaderboardPreferenceAsync(string userId, bool optIn, string? alias, CancellationToken cancellationToken = default)
    {
        alias = string.IsNullOrWhiteSpace(alias) ? null : alias.Trim();
        if (alias is { Length: > 60 }) throw Common.BusinessRule.Violation("Бүркеншік атау 60 таңбадан аспауы керек.");
        if (alias is not null && alias.Contains('@')) throw Common.BusinessRule.Violation("Бүркеншік атауда email көрсетуге болмайды.");
        var profile = await db.UserProfiles.SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);
        if (profile is null)
        {
            profile = new Models.Identity.UserProfile { UserId = userId };
            db.UserProfiles.Add(profile);
        }
        profile.LeaderboardOptIn = optIn;
        profile.LeaderboardAlias = alias;
        await db.SaveChangesAsync(cancellationToken);
    }
}
