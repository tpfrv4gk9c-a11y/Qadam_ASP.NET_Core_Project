using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Identity;
using Qadam.Models.Learning;

namespace Qadam.Models.AI;

/// <summary>
/// AI ұсынған нақты материал. ResourceId тек сервер берген кандидаттар тізімінен болуы мүмкін (валидатор тексереді).
/// <see cref="Content"/> — ұсыныстың себебі (Reason). Тарих сақталады: жаңа ұсыныстар бұрынғыларын Expired етеді, жоймайды.
/// </summary>
public sealed class Recommendation : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public int? ResourceId { get; set; }
    public Resource? Resource { get; set; }
    /// <summary>Дереккөз түрі: "ai-material".</summary>
    [Required, MaxLength(80)] public string Type { get; set; } = string.Empty;
    /// <summary>Неліктен ұсынылды (Reason).</summary>
    [Required, MaxLength(4000)] public string Content { get; set; } = string.Empty;
    [MaxLength(500)] public string? LearningGoal { get; set; }
    [MaxLength(1000)] public string? BatchSummary { get; set; }
    public RecommendationPriority Priority { get; set; } = RecommendationPriority.Medium;
    public RecommendationPurpose Purpose { get; set; }
    public RecommendationStatus Status { get; set; } = RecommendationStatus.Active;
    public bool IsDismissed { get; set; }
    [MaxLength(40)] public string? Provider { get; set; }
    [MaxLength(120)] public string? Model { get; set; }
    [MaxLength(40)] public string? PromptVersion { get; set; }
    [MaxLength(64)] public string? InputHash { get; set; }
    [MaxLength(32)] public string? BatchId { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? OpenedAt { get; set; }
    public DateTime? DismissedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
