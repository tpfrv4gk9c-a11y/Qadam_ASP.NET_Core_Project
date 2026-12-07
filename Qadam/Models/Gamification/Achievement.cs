using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.Models.Gamification;

public sealed class Achievement : BaseEntity
{
    [Required, MaxLength(80)] public string Code { get; set; } = string.Empty;
    [Required, MaxLength(160)] public string Name { get; set; } = string.Empty;
    [Required, MaxLength(1000)] public string Description { get; set; } = string.Empty;
    public ICollection<UserAchievement> Users { get; set; } = [];
}
