using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Gamification;

namespace Qadam.Services.Gamification;

/// <summary>Жетістік метрикасының түрі (Achievement.Category). Әр түр нақты студент деректерінен есептеледі.</summary>
public static class AchievementMetric
{
    public const string Lessons = "Lessons";
    public const string Tests = "Tests";
    public const string PerfectScore = "PerfectScore";
    public const string Assignments = "Assignments";
    public const string Courses = "Courses";
    public const string Xp = "Xp";
    public const string Level = "Level";
    public const string Streak = "Streak";

    public static string ToDisplay(string category) => category switch
    {
        Lessons => "Сабақтар",
        Tests or PerfectScore => "Тесттер",
        Assignments => "Тапсырмалар",
        Courses => "Курстар",
        Xp or Level => "XP және деңгей",
        Streak => "Тұрақтылық",
        _ => category
    };

    public static string UnitFor(string category) => category switch
    {
        Lessons => "сабақ",
        Tests => "тест",
        PerfectScore => "100% нәтиже",
        Assignments => "тапсырма",
        Courses => "курс",
        Xp => "XP",
        Level => "деңгей",
        Streak => "күн",
        _ => string.Empty
    };
}

public sealed record AchievementDefinition(string Code, string Name, string Description, string Category, int Threshold, string IconKey, int SortOrder);

/// <summary>
/// Жетістіктердің анықтамалығы (reference data, demo емес). Барлық ортада StartupTasks арқылы idempotent синхрондалады.
/// MVP-де жетістік қосымша XP бермейді (рекурсивті марапат және шексіз XP циклдарының алдын алу).
/// </summary>
public static class AchievementCatalog
{
    public static readonly IReadOnlyList<AchievementDefinition> All =
    [
        new("FIRST_STEP", "Алғашқы қадам", "Бір сабақты аяқтаңыз.", AchievementMetric.Lessons, 1, "footsteps", 10),
        new("STUDY_5", "Білімге құштар", "5 сабақты аяқтаңыз.", AchievementMetric.Lessons, 5, "book", 20),
        new("STUDY_20", "Зерттеуші", "20 сабақты аяқтаңыз.", AchievementMetric.Lessons, 20, "compass", 30),
        new("FIRST_TEST", "Алғашқы жеңіс", "Бір тесттен сәтті өтіңіз.", AchievementMetric.Tests, 1, "check", 40),
        new("PERFECT_SCORE", "Мерген", "Бір тесттен 100% нәтиже алыңыз.", AchievementMetric.PerfectScore, 1, "target", 50),
        new("TEST_MASTER", "Білімпаз", "10 түрлі тесттен өтіңіз.", AchievementMetric.Tests, 10, "medal", 60),
        new("FIRST_ASSIGNMENT", "Алғашқы практика", "Бір тапсырмадан кемінде 60% алыңыз.", AchievementMetric.Assignments, 1, "code", 70),
        new("CODER", "Бағдарламашы", "5 түрлі тапсырмадан кемінде 60% алыңыз.", AchievementMetric.Assignments, 5, "terminal", 80),
        new("FIRST_COURSE", "Білім жолы", "Бір курсты толық аяқтаңыз.", AchievementMetric.Courses, 1, "graduation", 90),
        new("XP_100", "Алғашқы жүздік", "100 XP жинаңыз.", AchievementMetric.Xp, 100, "bolt", 100),
        new("XP_500", "Тәжірибе жинаушы", "500 XP жинаңыз.", AchievementMetric.Xp, 500, "bolt", 110),
        new("XP_1000", "Мыңдық белес", "1000 XP жинаңыз.", AchievementMetric.Xp, 1000, "trophy", 120),
        new("LEVEL_5", "Жаңа белес", "5-деңгейге жетіңіз.", AchievementMetric.Level, 5, "star", 130),
        new("LEVEL_10", "Тәжірибелі", "10-деңгейге жетіңіз.", AchievementMetric.Level, 10, "crown", 140),
        new("STREAK_3", "Тұрақтылық", "3 күн қатарынан оқыңыз.", AchievementMetric.Streak, 3, "flame", 150),
        new("STREAK_7", "Тоқтаусыз", "7 күн қатарынан оқыңыз.", AchievementMetric.Streak, 7, "flame", 160),
        new("STREAK_30", "Темір тәртіп", "30 күн қатарынан оқыңыз.", AchievementMetric.Streak, 30, "shield", 170)
    ];

    /// <summary>Анықтамаларды кодтар бойынша қосады/жаңартады. Каталогта жоқ ескі кодтар өшірілмейді, тек IsActive = false.</summary>
    public static async Task<int> SyncAsync(ApplicationDbContext db, CancellationToken cancellationToken = default)
    {
        var existing = await db.Achievements.ToDictionaryAsync(x => x.Code, cancellationToken);
        var changes = 0;
        foreach (var d in All)
        {
            if (!existing.TryGetValue(d.Code, out var a))
            {
                db.Achievements.Add(new Achievement { Code = d.Code, Name = d.Name, Description = d.Description, Category = d.Category, Threshold = d.Threshold, IconKey = d.IconKey, SortOrder = d.SortOrder, IsActive = true });
                changes++;
                continue;
            }
            if (a.Name == d.Name && a.Description == d.Description && a.Category == d.Category && a.Threshold == d.Threshold && a.IconKey == d.IconKey && a.SortOrder == d.SortOrder && a.IsActive) continue;
            a.Name = d.Name; a.Description = d.Description; a.Category = d.Category; a.Threshold = d.Threshold; a.IconKey = d.IconKey; a.SortOrder = d.SortOrder; a.IsActive = true;
            changes++;
        }
        var codes = All.Select(x => x.Code).ToHashSet();
        foreach (var stale in existing.Values.Where(x => !codes.Contains(x.Code) && x.IsActive)) { stale.IsActive = false; changes++; }
        if (changes > 0) await db.SaveChangesAsync(cancellationToken);
        return changes;
    }
}
