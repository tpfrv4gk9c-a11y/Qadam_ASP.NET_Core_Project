using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.AI;
using Qadam.Services.AI.Providers;
using Qadam.Services.Gamification;

namespace Qadam.Services.AI.Usage;

public sealed record AiHealthResult(DateTime CheckedAt, bool Ok, AiErrorCategory Category, long LatencyMs, string? Model);

/// <summary>Provider-дің соңғы нақты тексеріс нәтижесі (process жадында). Тексерілмесе — null («Тексерілмеген»).</summary>
public sealed class AiHealthState
{
    public AiHealthResult? Last { get; set; }
}

public sealed record AiFeatureUsage(AiFeature Feature, int Total, int Failed, int CacheHits);
public sealed record AiRecentError(DateTime At, AiFeature Feature, AiErrorCategory Category, string? Model);

public sealed record AiAdminSummary(bool Enabled, bool Available, string? UnavailableReason, string Provider, string Model, int Total, int Today,
    int Succeeded, int Failed, int CacheHits, int Pending, long KnownTokens, int UnknownTokenRequests, double? AverageDurationMs,
    IReadOnlyList<AiFeatureUsage> ByFeature, IReadOnlyList<AiRecentError> RecentErrors, AiHealthResult? Health)
{
    /// <summary>Есептелген сервис күйі (конфигурация + соңғы нақты provider жауабы).</summary>
    public AiServiceState State { get; init; }
    /// <summary>Күй анықталған соңғы нақты provider жауабының уақыты (UTC), болмаса null.</summary>
    public DateTime? StateObservedAt { get; init; }
}

public interface IAiAdminService
{
    Task<AiAdminSummary> GetSummaryAsync(CancellationToken cancellationToken = default);
    Task<AiHealthResult> CheckProviderAsync(string adminId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Admin үшін read-only AI статистикасы. Студенттердің чат/талдау мазмұны көрсетілмейді — тек агрегат.
/// API кілті ешқашан көрсетілмейді. Provider тексерісі тек Admin батырмасымен (бір шағын сұраныс, квотаға есептеледі).
/// </summary>
public sealed class AiAdminService(ApplicationDbContext db, AiAvailability availability, AiHealthState health, IAiProvider provider,
    IAiUsageService usage, LearningClock clock) : IAiAdminService
{
    public async Task<AiAdminSummary> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var logs = db.AiUsageLogs.AsNoTracking();
        var dayStart = clock.StartOfDayUtc(clock.Today);
        var byFeature = await logs.GroupBy(x => x.Feature)
            .Select(g => new AiFeatureUsage(g.Key, g.Count(), g.Count(x => x.Status == AiUsageStatus.Failed), g.Count(x => x.CacheHit)))
            .ToListAsync(cancellationToken);
        var completed = logs.Where(x => x.Status == AiUsageStatus.Succeeded);
        var durations = await completed.Where(x => x.DurationMs != null).Select(x => x.DurationMs!.Value).ToListAsync(cancellationToken);
        var lastProviderLog = await logs.Where(x => x.ProviderAttempts > 0 && x.Status != AiUsageStatus.Pending)
            .OrderByDescending(x => x.Id).Select(x => new { x.StartedAt, x.Status, x.ErrorCategory }).FirstOrDefaultAsync(cancellationToken);
        (DateTime At, bool Ok, AiErrorCategory Category)? observed = lastProviderLog is null ? null
            : (lastProviderLog.StartedAt, lastProviderLog.Status == AiUsageStatus.Succeeded, lastProviderLog.ErrorCategory);
        if (health.Last is { } h && (observed is null || h.CheckedAt >= observed.Value.At)) observed = (h.CheckedAt, h.Ok, h.Category);
        var state = ResolveState(availability.Options.Enabled, availability.IsAvailable, observed?.Ok, observed?.Category ?? AiErrorCategory.None);
        return new AiAdminSummary(availability.Options.Enabled, availability.IsAvailable, availability.UnavailableReason, availability.Provider, availability.Model,
            await logs.CountAsync(x => !x.CacheHit, cancellationToken),
            await logs.CountAsync(x => !x.CacheHit && x.StartedAt >= dayStart, cancellationToken),
            await completed.CountAsync(cancellationToken),
            await logs.CountAsync(x => x.Status == AiUsageStatus.Failed, cancellationToken),
            await logs.CountAsync(x => x.CacheHit, cancellationToken),
            await logs.CountAsync(x => x.Status == AiUsageStatus.Pending, cancellationToken),
            await logs.SumAsync(x => (long)(x.TotalTokens ?? 0), cancellationToken),
            await logs.CountAsync(x => x.ProviderAttempts > 0 && x.TotalTokens == null, cancellationToken),
            durations.Count == 0 ? null : Math.Round(durations.Average(), 0),
            byFeature.OrderBy(x => x.Feature).ToList(),
            await logs.Where(x => x.Status == AiUsageStatus.Failed || x.Status == AiUsageStatus.Expired).OrderByDescending(x => x.Id).Take(10)
                .Select(x => new AiRecentError(x.StartedAt, x.Feature, x.ErrorCategory, x.Model)).ToListAsync(cancellationToken),
            health.Last) { State = state, StateObservedAt = state is AiServiceState.Disabled or AiServiceState.NotConfigured ? null : observed?.At };
    }

    /// <summary>Күйді анықтау: конфигурация → соңғы нақты provider нәтижесі. Тексерілмесе «Бапталған, бірақ тексерілмеген».</summary>
    public static AiServiceState ResolveState(bool enabled, bool configured, bool? lastOk, AiErrorCategory lastCategory)
    {
        if (!enabled) return AiServiceState.Disabled;
        if (!configured) return AiServiceState.NotConfigured;
        if (lastOk is null) return AiServiceState.ConfiguredNotVerified;
        if (lastOk.Value) return AiServiceState.Available;
        return lastCategory switch
        {
            AiErrorCategory.Unauthorized or AiErrorCategory.Forbidden => AiServiceState.InvalidCredentials,
            AiErrorCategory.RateLimited => AiServiceState.RateLimited,
            AiErrorCategory.NotConfigured or AiErrorCategory.Cancelled => AiServiceState.ConfiguredNotVerified,
            AiErrorCategory.ProviderUnavailable or AiErrorCategory.Network or AiErrorCategory.Timeout or AiErrorCategory.ModelUnavailable => AiServiceState.ProviderUnavailable,
            // Жауап келді, бірақ мазмұны жарамсыз (schema/валидация) — provider байланысы жұмыс істейді.
            _ => AiServiceState.Available
        };
    }

    public async Task<AiHealthResult> CheckProviderAsync(string adminId, CancellationToken cancellationToken = default)
    {
        if (!availability.IsAvailable)
            return health.Last = new AiHealthResult(clock.UtcNow, false, AiErrorCategory.NotConfigured, 0, null);
        var reservation = await usage.ReserveAsync(adminId, AiFeature.HealthCheck, cancellationToken);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var response = await provider.CompleteAsync(new AiRequest(AiFeature.HealthCheck, "Reply with the single word OK.", [AiChatMessage.User("ping")], MaxOutputTokens: 200), cancellationToken);
            await usage.CompleteAsync(reservation, response, response.Usage);
            return health.Last = new AiHealthResult(clock.UtcNow, true, AiErrorCategory.None, stopwatch.ElapsedMilliseconds, response.Model);
        }
        catch (AiProviderException ex)
        {
            await usage.FailAsync(reservation, ex.Category, ex.Attempts, stopwatch.ElapsedMilliseconds);
            return health.Last = new AiHealthResult(clock.UtcNow, false, ex.Category, stopwatch.ElapsedMilliseconds, null);
        }
    }
}
