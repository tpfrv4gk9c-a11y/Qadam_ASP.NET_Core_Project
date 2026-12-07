using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.Models.Gamification;

/// <summary>Жетістік анықтамасы (reference data). Code тұрақты және UNIQUE; Name — көрсетілетін атауы (Title).</summary>
public sealed class Achievement : BaseEntity
{
    [Required, MaxLength(80)] public string Code { get; set; } = string.Empty;
    [Required, MaxLength(160)] public string Name { get; set; } = string.Empty;
    [Required, MaxLength(1000)] public string Description { get; set; } = string.Empty;
    /// <summary>Алдын ала анықталған SVG белгішесінің кілті (raw SVG сақталмайды).</summary>
    [Required, MaxLength(40)] public string IconKey { get; set; } = "star";
    /// <summary>Learning / Tests / Assignments / Courses / Xp / Level / Streak.</summary>
    [Required, MaxLength(40)] public string Category { get; set; } = "Learning";
    public int Threshold { get; set; } = 1;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<UserAchievement> Users { get; set; } = [];
}
