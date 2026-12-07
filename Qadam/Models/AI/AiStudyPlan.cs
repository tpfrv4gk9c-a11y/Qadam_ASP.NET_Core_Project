using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Identity;
using Qadam.Models.Learning;

namespace Qadam.Models.AI;

/// <summary>AI құрған 7 күндік оқу жоспары. Прогресс сақталмайды — ResourceProgress-тен есептеледі.</summary>
public sealed class AiStudyPlan : BaseEntity
{
    [Required] public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int MinutesPerDay { get; set; }
    [Required, MaxLength(180)] public string Title { get; set; } = string.Empty;
    [MaxLength(1000)] public string? Summary { get; set; }
    public bool IsActive { get; set; } = true;
    [MaxLength(40)] public string? Provider { get; set; }
    [MaxLength(120)] public string? Model { get; set; }
    [MaxLength(40)] public string? PromptVersion { get; set; }
    public ICollection<AiStudyPlanItem> Items { get; set; } = [];
}

public sealed class AiStudyPlanItem : BaseEntity
{
    public int StudyPlanId { get; set; }
    public AiStudyPlan StudyPlan { get; set; } = null!;
    [Range(1, 7)] public int Day { get; set; }
    [Required, MaxLength(180)] public string Title { get; set; } = string.Empty;
    [MaxLength(500)] public string? Goal { get; set; }
    /// <summary>Болжамды уақыт (минут) — өлшенген факт емес.</summary>
    public int EstimatedMinutes { get; set; }
    /// <summary>Валидацияланған материал id-лері, үтірмен ("12,13").</summary>
    [MaxLength(200)] public string ResourceIds { get; set; } = string.Empty;
}
