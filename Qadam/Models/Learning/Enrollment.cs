using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.Learning;

public sealed class Enrollment : BaseEntity
{
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser Student { get; set; } = null!;
    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;
}
