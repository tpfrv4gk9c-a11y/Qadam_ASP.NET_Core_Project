using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.Analytics;

public sealed class AnalyticsEvent : BaseEntity
{
    [Required, MaxLength(200)] public string EventKey { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    [Required, MaxLength(80)] public string EventType { get; set; } = string.Empty;
    [Required, MaxLength(80)] public string SourceType { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string SourceId { get; set; } = string.Empty;
    [MaxLength(4000)] public string? MetadataJson { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
