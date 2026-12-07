using System.ComponentModel.DataAnnotations;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.AI;

/// <summary>
/// AI талдауы (Phase 03: тест қателерін талдау). <see cref="Result"/> — тек серверде валидацияланған JSON (raw prompt/жауап сақталмайды).
/// Кэш кілті: <see cref="InputHash"/> = SHA-256(студент, attempt, snapshot hash, prompt нұсқасы, модель, тіл).
/// </summary>
public sealed class AiAnalysis : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public int? TestAttemptId { get; set; }
    public TestAttempt? TestAttempt { get; set; }
    [Required, MaxLength(80)] public string Type { get; set; } = string.Empty;
    /// <summary>Жеке деректерсіз қысқа сипаттама (мысалы, "Тест: ...; қате: 2/5").</summary>
    [Required, MaxLength(4000)] public string InputSummary { get; set; } = string.Empty;
    /// <summary>Валидацияланған талдау JSON-ы (AnalysisJson). Completed болмаса бос.</summary>
    [Required, MaxLength(12000)] public string Result { get; set; } = string.Empty;

    [MaxLength(40)] public string? Provider { get; set; }
    [MaxLength(120)] public string? Model { get; set; }
    [MaxLength(40)] public string? PromptVersion { get; set; }
    [MaxLength(10)] public string Language { get; set; } = "kk";
    [MaxLength(64)] public string? InputHash { get; set; }
    public AiRequestStatus Status { get; set; } = AiRequestStatus.Pending;
    public AiErrorCategory ErrorCategory { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public int? TotalTokens { get; set; }
}
