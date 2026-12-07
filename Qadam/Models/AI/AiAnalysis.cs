using System.ComponentModel.DataAnnotations;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.AI;

public sealed class AiAnalysis : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public int? TestAttemptId { get; set; }
    public TestAttempt? TestAttempt { get; set; }
    [Required, MaxLength(80)] public string Type { get; set; } = string.Empty;
    [Required, MaxLength(4000)] public string InputSummary { get; set; } = string.Empty;
    [Required, MaxLength(12000)] public string Result { get; set; } = string.Empty;
}
