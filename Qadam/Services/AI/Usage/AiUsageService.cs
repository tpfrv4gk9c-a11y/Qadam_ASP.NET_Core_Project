using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.AI;
using Qadam.Options;
using Qadam.Services.AI.Providers;
using Qadam.Services.Common;
using Qadam.Services.Gamification;

namespace Qadam.Services.AI.Usage;

/// <summary>AI қолжетімділігі: тек конфигурациядан (provider-ге сұраныс жібермейді).</summary>
public sealed class AiAvailability(IOptions<AiOptions> options, IHostEnvironment environment)
{
    public AiOptions Options => options.Value;
    public string Provider => options.Value.Provider;
    public string Model => options.Value.Model;
    public bool IsAvailable => UnavailableReason is null;

    public string? UnavailableReason
    {
        get
        {
            var o = options.Value;
            if (!o.Enabled) return "AI функциялары өшірулі (Ai:Enabled = false).";
            if (!string.IsNullOrWhiteSpace(o.ApiKey) && AiOptions.IsPlaceholderKey(o.ApiKey)) return "Ai:ApiKey мәні үлгі (placeholder) сияқты — нақты Groq кілтін қойыңыз.";
            if (!o.HasApiKey) return "AI provider API кілті конфигурацияланбаған.";
            if (!o.IsEndpointAllowed(environment.IsEnvironment("Testing"))) return "AI provider endpoint-і рұқсат етілмеген.";
            return null;
        }
    }
}

public enum AiQuotaRejection { UserConcurrency, GlobalConcurrency, PerMinute, Daily, TokenBudget }

public sealed record AiQuotaInfo(int UsedToday, int DailyLimit, int UsedLastMinute, int PerMinuteLimit, int TokensToday, int TokenBudget)
{
    public int RemainingToday => Math.Max(0, DailyLimit - UsedToday);
}

public static class AiQuota
{
    private const string Marker = "Qadam.AiQuota";

    public static InvalidOperationException Exceeded(AiQuotaRejection reason)
    {
        var ex = BusinessRule.Violation(reason switch
        {
            AiQuotaRejection.UserConcurrency => "Алдыңғы AI сұранысыңыз әлі орындалуда. Аяқталғанын күтіңіз.",
            AiQuotaRejection.GlobalConcurrency => "AI сервисі қазір бос емес. Бірнеше секундтан кейін қайталаңыз.",
            AiQuotaRejection.PerMinute => "Минуттық AI лимиті таусылды. Біраз күтіп, қайталаңыз.",
            AiQuotaRejection.Daily => "Бүгінгі AI сұраныс лимиті таусылды. Ертең қайталаңыз.",
            _ => "Бүгінгі AI token бюджеті таусылды. Ертең қайталаңыз."
        });
        ex.Data[Marker] = reason;
        return ex;
    }

    public static AiQuotaRejection? ReasonOf(Exception ex) => ex.Data[Marker] as AiQuotaRejection?;
}

/// <summary>
/// AI пайдалану журналы + квота. Резерв <c>BEGIN IMMEDIATE</c> транзакциясында атомарлы алынады (параллель сұраныстар лимиттен аса алмайды),
/// барлық есеп DB-да (restart квотаны тазаламайды). Provider шақыруы транзакциядан ТЫС орындалады.
/// Квотаға есептеледі: provider-ге жіберілген әр сұраныс (сәтсіз болса да). Есептелмейді: кэш, provider-ге жетпей тоқтаған сұраныс.
/// </summary>
public interface IAiUsageService
{
    Task<int> ReserveAsync(string userId, AiFeature feature, CancellationToken cancellationToken = default);
    Task CompleteAsync(int reservationId, AiResponse response, AiUsage totalUsage, CancellationToken cancellationToken = default);
    Task FailAsync(int reservationId, AiErrorCategory category, int attempts, long durationMs, AiUsage? usage = null, CancellationToken cancellationToken = default);
    Task LogCacheHitAsync(string userId, AiFeature feature, CancellationToken cancellationToken = default);
    Task<AiQuotaInfo> GetQuotaAsync(string userId, CancellationToken cancellationToken = default);
    Task<int> ExpireStaleAsync(bool all = false, CancellationToken cancellationToken = default);
}

public sealed class AiUsageService(ApplicationDbContext db, IOptions<AiOptions> options, LearningClock clock) : IAiUsageService
{
    private AiOptions O => options.Value;

    public async Task<int> ReserveAsync(string userId, AiFeature feature, CancellationToken cancellationToken = default)
    {
        var own = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            await ExpireStaleAsync(false, cancellationToken);
            var now = clock.UtcNow;
            if (await db.AiUsageLogs.CountAsync(x => x.UserId == userId && x.Status == AiUsageStatus.Pending, cancellationToken) >= O.MaxConcurrentRequestsPerUser)
                throw AiQuota.Exceeded(AiQuotaRejection.UserConcurrency);
            if (await db.AiUsageLogs.CountAsync(x => x.Status == AiUsageStatus.Pending, cancellationToken) >= O.MaxGlobalConcurrentRequests)
                throw AiQuota.Exceeded(AiQuotaRejection.GlobalConcurrency);
            var quota = await GetQuotaAsync(userId, cancellationToken);
            if (quota.UsedLastMinute >= O.MaxRequestsPerMinute) throw AiQuota.Exceeded(AiQuotaRejection.PerMinute);
            if (quota.UsedToday >= O.MaxRequestsPerDay) throw AiQuota.Exceeded(AiQuotaRejection.Daily);
            if (quota.TokensToday >= O.DailyTokenBudgetPerUser) throw AiQuota.Exceeded(AiQuotaRejection.TokenBudget);

            var log = new AiUsageLog
            {
                UserId = userId, Feature = feature, Provider = O.Provider, Model = O.Model,
                Status = AiUsageStatus.Pending, CountsTowardQuota = true, StartedAt = now
            };
            db.AiUsageLogs.Add(log);
            await db.SaveChangesAsync(cancellationToken);
            if (own is not null) await own.CommitAsync(cancellationToken);
            return log.Id;
        }
        finally
        {
            if (own is not null) await own.DisposeAsync();
        }
    }

    public async Task CompleteAsync(int reservationId, AiResponse response, AiUsage totalUsage, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        await db.AiUsageLogs.Where(x => x.Id == reservationId).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, AiUsageStatus.Succeeded)
            .SetProperty(x => x.Model, response.Model)
            .SetProperty(x => x.InputTokens, totalUsage.InputTokens)
            .SetProperty(x => x.OutputTokens, totalUsage.OutputTokens)
            .SetProperty(x => x.TotalTokens, totalUsage.TotalTokens)
            .SetProperty(x => x.ProviderAttempts, response.Attempts)
            .SetProperty(x => x.ProviderRequestId, response.ProviderRequestId)
            .SetProperty(x => x.DurationMs, (int)Math.Min(int.MaxValue, response.DurationMs))
            .SetProperty(x => x.CompletedAt, now), CancellationToken.None);
    }

    public async Task FailAsync(int reservationId, AiErrorCategory category, int attempts, long durationMs, AiUsage? usage = null, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var status = category == AiErrorCategory.Cancelled ? AiUsageStatus.Cancelled : AiUsageStatus.Failed;
        // Provider-ге жетпеген (attempts = 0) сұраныс квотаға есептелмейді.
        await db.AiUsageLogs.Where(x => x.Id == reservationId).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, status)
            .SetProperty(x => x.ErrorCategory, category)
            .SetProperty(x => x.CountsTowardQuota, attempts > 0)
            .SetProperty(x => x.ProviderAttempts, attempts)
            .SetProperty(x => x.InputTokens, usage == null ? null : usage.InputTokens)
            .SetProperty(x => x.OutputTokens, usage == null ? null : usage.OutputTokens)
            .SetProperty(x => x.TotalTokens, usage == null ? null : usage.TotalTokens)
            .SetProperty(x => x.DurationMs, (int)Math.Min(int.MaxValue, durationMs))
            .SetProperty(x => x.CompletedAt, now), CancellationToken.None);
    }

    public async Task LogCacheHitAsync(string userId, AiFeature feature, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        db.AiUsageLogs.Add(new AiUsageLog
        {
            UserId = userId, Feature = feature, Provider = O.Provider, Model = O.Model, Status = AiUsageStatus.CacheHit,
            CacheHit = true, CountsTowardQuota = false, StartedAt = now, CompletedAt = now, DurationMs = 0
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<AiQuotaInfo> GetQuotaAsync(string userId, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var dayStart = clock.StartOfDayUtc(clock.Today);
        var minuteAgo = now.AddMinutes(-1);
        var counted = db.AiUsageLogs.AsNoTracking().Where(x => x.UserId == userId && x.CountsTowardQuota && x.StartedAt >= dayStart);
        var today = await counted.CountAsync(cancellationToken);
        var lastMinute = await counted.CountAsync(x => x.StartedAt >= minuteAgo, cancellationToken);
        var tokens = await counted.SumAsync(x => x.TotalTokens ?? 0, cancellationToken);
        return new AiQuotaInfo(today, O.MaxRequestsPerDay, lastMinute, O.MaxRequestsPerMinute, tokens, O.DailyTokenBudgetPerUser);
    }

    /// <summary>Ұзақ «Pending» резервтер мен талдауларды Expired етеді. all=true — іске қосылғанда (process-те орындалып жатқан сұраныс жоқ).</summary>
    public async Task<int> ExpireStaleAsync(bool all = false, CancellationToken cancellationToken = default)
    {
        var threshold = all ? DateTime.MaxValue : clock.UtcNow.AddMinutes(-O.PendingTimeoutMinutes);
        var logs = await db.AiUsageLogs.Where(x => x.Status == AiUsageStatus.Pending && x.StartedAt < threshold)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, AiUsageStatus.Expired).SetProperty(x => x.ErrorCategory, AiErrorCategory.Timeout), cancellationToken);
        var analyses = await db.AiAnalyses.Where(x => x.Status == AiRequestStatus.Pending && (all || x.CreatedAt < threshold))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, AiRequestStatus.Expired).SetProperty(x => x.ErrorCategory, AiErrorCategory.Timeout), cancellationToken);
        return logs + analyses;
    }
}
