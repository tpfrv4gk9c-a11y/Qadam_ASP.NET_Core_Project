using System.ComponentModel.DataAnnotations;

namespace Qadam.ViewModels.Account;

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "Email енгізіңіз."), EmailAddress(ErrorMessage = "Email форматы қате."), Display(Name = "Email")] public string Email { get; set; } = string.Empty;
    [Required(ErrorMessage = "Құпиясөз енгізіңіз."), DataType(DataType.Password), Display(Name = "Құпиясөз")] public string Password { get; set; } = string.Empty;
    [Display(Name = "Мені есте сақтау")] public bool RememberMe { get; set; }
    [StringLength(2048)] public string? ReturnUrl { get; set; }
}
