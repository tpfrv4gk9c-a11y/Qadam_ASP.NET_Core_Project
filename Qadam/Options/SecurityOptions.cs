using System.ComponentModel.DataAnnotations;

namespace Qadam.Options;

public sealed class SecurityOptions
{
    public const string SectionName = "Security";
    [Range(5, 1440)] public int SessionMinutes { get; init; } = 60;
    [Range(3, 20)] public int MaxFailedAccessAttempts { get; init; } = 5;
    [Range(1, 1440)] public int LockoutMinutes { get; init; } = 15;
    /// <summary>Cookie security stamp тексеру аралығы. Бұғатталған/құпиясөзі ауысқан пайдаланушы сессиясы осы уақыт ішінде жабылады.</summary>
    [Range(0, 3600)] public int SecurityStampValidationSeconds { get; init; } = 60;
    /// <summary>Login/Register үшін бір IP-ден рұқсат етілген сұраныс саны (терезе ішінде).</summary>
    [Range(1, 10000)] public int AuthRateLimitPermits { get; init; } = 10;
    [Range(1, 60)] public int AuthRateLimitWindowMinutes { get; init; } = 5;
}
