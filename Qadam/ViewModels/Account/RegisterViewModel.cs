using System.ComponentModel.DataAnnotations;

namespace Qadam.ViewModels.Account;

public sealed class RegisterViewModel
{
    [Required(ErrorMessage = "Аты-жөніңізді енгізіңіз."), StringLength(160, MinimumLength = 2, ErrorMessage = "Аты-жөні 2–160 таңба болуы керек."), Display(Name = "Толық аты-жөні")]
    public string FullName { get; set; } = string.Empty;
    [Required(ErrorMessage = "Email енгізіңіз."), EmailAddress(ErrorMessage = "Email форматы қате."), StringLength(256), Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;
    [Required(ErrorMessage = "Құпиясөз енгізіңіз."), DataType(DataType.Password), StringLength(100, MinimumLength = 8, ErrorMessage = "Құпиясөз кемінде 8 таңба болуы керек."), Display(Name = "Құпиясөз")]
    public string Password { get; set; } = string.Empty;
    [Required(ErrorMessage = "Құпиясөзді қайталаңыз."), DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "Құпиясөздер сәйкес емес."), Display(Name = "Құпиясөзді растау")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
