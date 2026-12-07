using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.AI;

/// <summary>
/// AI пайдалану журналы және квота резерві (DB-да — restart квотаны айналып өтпейді).
/// Prompt, жауап мәтіні, API кілті сақталмайды. Token саны provider бермесе null (белгісіз).
/// </summary>
public sealed class AiUsageLog : BaseEntity
{
    [Required] public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public AiFeature Feature { get; set; }
    [MaxLength(40)] public string? Provider { get; set; }
    [MaxLength(120)] public string? Model { get; set; }
    public AiUsageStatus Status { get; set; }
    public AiErrorCategory ErrorCategory { get; set; }
    public bool CacheHit { get; set; }
    /// <summary>Күндік квотаға есептеледі ме (provider-ге жіберілген сұраныстар — иә; кэш — жоқ).</summary>
    public bool CountsTowardQuota { get; set; }
    public int ProviderAttempts { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public int? TotalTokens { get; set; }
    public int? DurationMs { get; set; }
    [MaxLength(100)] public string? ProviderRequestId { get; set; }
    /// <summary>TimeProvider бойынша басталу уақыты (квота терезелері осы бойынша).</summary>
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
