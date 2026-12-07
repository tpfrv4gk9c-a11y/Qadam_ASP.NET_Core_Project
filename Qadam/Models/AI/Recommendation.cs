using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Identity;
using Qadam.Models.Learning;

namespace Qadam.Models.AI;

public sealed class Recommendation : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    [Required, MaxLength(80)] public string Type { get; set; } = string.Empty;
    [Required, MaxLength(4000)] public string Content { get; set; } = string.Empty;
    public bool IsDismissed { get; set; }
}
