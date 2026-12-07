using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.Learning;

public sealed class ResourceProgress : BaseEntity
{
    public int ResourceId { get; set; }
    public Resource Resource { get; set; } = null!;
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser Student { get; set; } = null!;
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
}
