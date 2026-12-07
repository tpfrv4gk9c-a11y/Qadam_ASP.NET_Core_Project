using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.Gamification;

public sealed class UserAchievement : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public int AchievementId { get; set; }
    public Achievement Achievement { get; set; } = null!;
    public DateTime AwardedAt { get; set; } = DateTime.UtcNow;
}
