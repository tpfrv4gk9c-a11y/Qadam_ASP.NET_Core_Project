namespace Qadam.Options;

/// <summary>
/// Барлық ортада (Production қоса) жұмыс істейтін қауіпсіз Admin bootstrap.
/// Құпиясөз тек env (Bootstrap__AdminPassword) немесе user-secrets арқылы беріледі.
/// </summary>
public sealed class BootstrapOptions
{
    public const string SectionName = "Bootstrap";
    public string? AdminEmail { get; init; }
    public string? AdminPassword { get; init; }
    public string AdminFullName { get; init; } = "Qadam Administrator";
}
