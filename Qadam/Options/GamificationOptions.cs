using System.ComponentModel.DataAnnotations;

namespace Qadam.Options;

/// <summary>
/// XP ережелері мен геймификация баптаулары (appsettings.json → "Gamification").
/// Мәндер марапат сәтінде XpEvent.Points-ке көшіріледі, сондықтан кейінгі өзгеріс бұрынғы ledger-ге әсер етпейді.
/// </summary>
public sealed class GamificationOptions
{
    public const string SectionName = "Gamification";

    [Range(0, 1000)] public int ResourceCompletedXp { get; init; } = 10;
    [Range(0, 1000)] public int TestFirstPassXp { get; init; } = 30;
    [Range(0, 1000)] public int AssignmentPassedXp { get; init; } = 40;
    /// <summary>Тапсырма XP-і үшін ең төменгі балл пайызы (Score / MaxScore × 100).</summary>
    [Range(1, 100)] public int AssignmentPassThresholdPercent { get; init; } = 60;
    [Range(0, 5000)] public int CourseCompletedXp { get; init; } = 50;
    /// <summary>Level = 1 + floor(TotalXp / XpPerLevel).</summary>
    [Range(10, 100000)] public int XpPerLevel { get; init; } = 100;
    /// <summary>Оқу күнінің шекарасы үшін уақыт белдеуі (IANA немесе Windows id). Код әдепкісі UTC, appsettings.json-да Asia/Almaty.</summary>
    [Required] public string TimeZoneId { get; init; } = "UTC";
    [Range(5, 100)] public int LeaderboardPageSize { get; init; } = 20;
    /// <summary>Іске қосылғанда XP backfill/reconciliation орындау (тек Development-те әдепкі бойынша қосулы).</summary>
    public bool ReconcileOnStartup { get; init; }
}
