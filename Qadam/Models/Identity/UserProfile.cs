using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.Models.Identity;

public sealed class UserProfile : BaseEntity
{
    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    [MaxLength(500)]
    public string? Biography { get; set; }

    [MaxLength(260)]
    public string? AvatarPath { get; set; }
}
