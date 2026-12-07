using Qadam.Services.Gamification;

namespace Qadam.ViewModels.Student;

public sealed class AchievementsViewModel
{
    public required LevelInfo Level { get; init; }
    public required IReadOnlyList<AchievementStatus> Statuses { get; init; }
    public int Unlocked => Statuses.Count(x => x.Unlocked);
    public int Locked => Statuses.Count - Unlocked;
    public IReadOnlyList<AchievementStatus> RecentlyUnlocked => Statuses.Where(x => x.Unlocked).OrderByDescending(x => x.UnlockedAt).Take(3).ToList();
    public AchievementStatus? Next => Statuses.Where(x => !x.Unlocked).OrderByDescending(x => x.ProgressPercent).ThenBy(x => x.Definition.SortOrder).FirstOrDefault();
    public IEnumerable<IGrouping<string, AchievementStatus>> ByCategory => Statuses.OrderBy(x => x.Definition.SortOrder).GroupBy(x => AchievementMetric.ToDisplay(x.Definition.Category));
}

public sealed class XpHistoryViewModel
{
    public required LevelInfo Level { get; init; }
    public required XpHistoryPage History { get; init; }
    public string? Error { get; init; }

    public static readonly (string? Value, string Label)[] Types =
    [
        (null, "Барлығы"), ("resource", "Материалдар"), ("test", "Тесттер"), ("assignment", "Тапсырмалар"), ("course", "Курстар")
    ];
}

public sealed class LeaderboardViewModel
{
    public required LeaderboardResult Result { get; init; }
}

/// <summary>Келесі ұсынылатын әрекет (dashboard): нақты деректерден таңдалады.</summary>
public sealed record NextAction(string Title, string Description, string Area, string Controller, string Action, object? RouteId);

public sealed record ToastItem(string Kind, string Title, string Text, string IconKey);
