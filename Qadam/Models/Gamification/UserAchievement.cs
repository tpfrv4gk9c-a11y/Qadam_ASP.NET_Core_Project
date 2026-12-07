using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.Gamification;

public sealed class UserAchievement : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public int AchievementId { get; set; }
    public Achievement Achievement { get; set; } = null!;
    /// <summary>Ашылған уақыты (UnlockedAt), UTC.</summary>
    public DateTime AwardedAt { get; set; } = DateTime.UtcNow;
    /// <summary>Студент хабарламаны көрген уақыт; null болса — бір рет toast көрсетіледі.</summary>
    public DateTime? SeenAt { get; set; }
}
