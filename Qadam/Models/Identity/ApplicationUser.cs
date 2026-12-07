using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Qadam.Models.Identity;

public sealed class ApplicationUser : IdentityUser
{
    [Required, MaxLength(160)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Bio { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public UserProfile? Profile { get; set; }
}
