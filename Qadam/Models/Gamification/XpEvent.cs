using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.Gamification;

public sealed class XpEvent : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    [Required, MaxLength(200)] public string EventKey { get; set; } = string.Empty;
    [Required, MaxLength(80)] public string SourceType { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string SourceId { get; set; } = string.Empty;
    [Required, MaxLength(80)] public string RuleCode { get; set; } = string.Empty;
    public int Points { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
