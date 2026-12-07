using System.ComponentModel.DataAnnotations;

namespace Qadam.ViewModels.Account;

public sealed class ProfileViewModel
{
    [Required(ErrorMessage = "Аты-жөніңізді енгізіңіз."), StringLength(160, MinimumLength = 2, ErrorMessage = "Аты-жөні 2–160 таңба болуы керек."), Display(Name = "Толық аты-жөні")] public string FullName { get; set; } = string.Empty;
    [StringLength(500, ErrorMessage = "Сипаттама 500 таңбадан аспауы керек."), Display(Name = "Қысқаша сипаттама")] public string? Biography { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    // Тек көрсету үшін (POST-та байланыстырылмайды — ProfileController бұл өрістерді әрқашан серверде қайта есептейді).
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public Qadam.Services.Gamification.GamificationSummary? Gamification { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? LeaderboardAlias { get; set; }
}

public sealed class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Қазіргі құпиясөзді енгізіңіз."), DataType(DataType.Password), Display(Name = "Қазіргі құпиясөз")] public string CurrentPassword { get; set; } = string.Empty;
    [Required(ErrorMessage = "Жаңа құпиясөзді енгізіңіз."), DataType(DataType.Password), StringLength(100, MinimumLength = 8, ErrorMessage = "Құпиясөз кемінде 8 таңба болуы керек."), Display(Name = "Жаңа құпиясөз")] public string NewPassword { get; set; } = string.Empty;
    [Required(ErrorMessage = "Жаңа құпиясөзді қайталаңыз."), DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Құпиясөздер сәйкес емес."), Display(Name = "Жаңа құпиясөзді растау")] public string ConfirmPassword { get; set; } = string.Empty;
}
