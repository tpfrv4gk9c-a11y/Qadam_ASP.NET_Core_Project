using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Identity;
using Qadam.Models.Learning;

namespace Qadam.Models.Gamification;

/// <summary>
/// XP ledger жазбасы — XP-дің жалғыз шынайы дереккөзі (TotalXp = SUM(Points)).
/// Жазба өзгермейді және жойылмайды (ApplicationDbContext.SaveChanges мұны тексереді).
/// <see cref="Points"/> — марапат кезіндегі конфигурациядан алынған сома (Amount); конфигурация кейін өзгерсе, тарих өзгермейді.
/// </summary>
public sealed class XpEvent : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    /// <summary>Детерминистік кілт: xp:{rule}:{studentId}:{sourceId}. UNIQUE.</summary>
    [Required, MaxLength(200)] public string EventKey { get; set; } = string.Empty;
    /// <summary>Resource / Test / Assignment / Course.</summary>
    [Required, MaxLength(80)] public string SourceType { get; set; } = string.Empty;
    /// <summary>Логикалық дереккөз id-і (attempt емес, тест id-і), сондықтан қайта тапсыру жаңа XP бермейді.</summary>
    [Required, MaxLength(100)] public string SourceId { get; set; } = string.Empty;
    /// <summary>Марапат себебінің коды (reason code): RESOURCE_COMPLETED, TEST_FIRST_PASS, ASSIGNMENT_PASSED, COURSE_COMPLETED.</summary>
    [Required, MaxLength(80)] public string RuleCode { get; set; } = string.Empty;
    public int Points { get; set; }
    /// <summary>Курс бойынша рейтинг және оқытушы есептері үшін.</summary>
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    /// <summary>Бастапқы оқу әрекетінің уақыты (UTC).</summary>
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
