using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.AI;
using Qadam.Models.Identity;
using Qadam.Options;
using Qadam.Services.AI.Prompts;
using Qadam.Services.AI.Providers;
using Qadam.Services.AI.Usage;
using Qadam.Services.AI.Validation;
using Qadam.Services.Common;
using Qadam.Services.Gamification;

namespace Qadam.Services.AI;

public sealed record AiExecution<T>(T Value, string Model, AiUsage Usage, int DroppedItems);

/// <summary>
/// Бір AI сұранысын орындау: (резерв алдын ала алынған) → provider (DB транзакциясынсыз) → валидация → ең көбі
/// <see cref="AiOptions.MaxRepairAttempts"/> түзету әрекеті → usage журналы. Жарамсыз жауап ешқашан сәтті деп белгіленбейді.
/// </summary>
public sealed class AiExecutor(IAiProvider provider, IAiUsageService usage, IOptions<AiOptions> options, ILogger<AiExecutor> logger)
{
    public string ProviderName => provider.Name;

    public async Task<AiExecution<T>> ExecuteAsync<T>(int reservationId, AiRequest request, Func<string, Validated<T>> validate, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var total = AiUsage.Unknown;
        var attempts = 0;
        var current = request;
        AiValidationException? lastValidation = null;
        for (var repair = 0; repair <= options.Value.MaxRepairAttempts; repair++)
        {
            AiResponse response;
            try
            {
                response = await provider.CompleteAsync(current, cancellationToken);
            }
            catch (AiProviderException ex)
            {
                await usage.FailAsync(reservationId, ex.Category, attempts + ex.Attempts, stopwatch.ElapsedMilliseconds, total);
                throw;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError("AI provider күтілмеген қате: {Type}", ex.GetType().Name);
                await usage.FailAsync(reservationId, AiErrorCategory.Unknown, attempts + 1, stopwatch.ElapsedMilliseconds, total);
                throw new AiProviderException(AiErrorCategory.Unknown, attempts: attempts + 1);
            }
            attempts += response.Attempts;
            total = total.Add(response.Usage);
            try
            {
                var validated = validate(response.Content);
                await usage.CompleteAsync(reservationId, response with { Attempts = attempts, DurationMs = stopwatch.ElapsedMilliseconds }, total);
                return new AiExecution<T>(validated.Value, response.Model, total, validated.DroppedItems);
            }
            catch (AiValidationException ex)
            {
                lastValidation = ex;
                logger.LogWarning("AI жауабы валидациядан өтпеді ({Feature}, {Category}), түзету {Repair}.", request.Feature, ex.Category, repair);
                current = AiPromptBuilder.Repair(request, response.Content, ex.Message);
            }
        }
        await usage.FailAsync(reservationId, lastValidation!.Category, attempts, stopwatch.ElapsedMilliseconds, total);
        throw new AiProviderException(lastValidation.Category, attempts: attempts);
    }
}

/// <summary>AI функцияларына келісім (UserProfile.AiConsentAt + нұсқа). Келісімсіз — provider-ге ешқандай дерек жіберілмейді.</summary>
public interface IAiConsentService
{
    Task<bool> HasConsentAsync(string userId, CancellationToken cancellationToken = default);
    Task GrantAsync(string userId, CancellationToken cancellationToken = default);
    Task RevokeAsync(string userId, CancellationToken cancellationToken = default);
}

public sealed class AiConsentService(ApplicationDbContext db, IOptions<AiOptions> options, LearningClock clock) : IAiConsentService
{
    public Task<bool> HasConsentAsync(string userId, CancellationToken cancellationToken = default) =>
        db.UserProfiles.AnyAsync(x => x.UserId == userId && x.AiConsentAt != null && x.AiConsentVersion == options.Value.ConsentVersion, cancellationToken);

    public async Task GrantAsync(string userId, CancellationToken cancellationToken = default)
    {
        var profile = await ProfileAsync(userId, cancellationToken);
        profile.AiConsentAt = clock.UtcNow;
        profile.AiConsentVersion = options.Value.ConsentVersion;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAsync(string userId, CancellationToken cancellationToken = default)
    {
        var profile = await ProfileAsync(userId, cancellationToken);
        profile.AiConsentAt = null;
        profile.AiConsentVersion = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<UserProfile> ProfileAsync(string userId, CancellationToken cancellationToken)
    {
        var profile = await db.UserProfiles.SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);
        if (profile is not null) return profile;
        profile = new UserProfile { UserId = userId };
        db.UserProfiles.Add(profile);
        return profile;
    }
}

/// <summary>Барлық AI функцияларына ортақ алғышарттар: келісім және қолжетімділік. Provider-ге дейін тексеріледі.</summary>
/// <summary>Студентке көрсетілетін AI мәтіндері (бір жерде).</summary>
public static class AiMessages
{
    public const string Unavailable = "Кешірім өтінеміз, жасанды интеллект (AI) қазір жұмыс істеп тұрған жоқ.";
    public const string UnavailableDetails = "AI қызметі уақытша қолжетімсіз. Платформаның қалған мүмкіндіктерін пайдалана аласыз.";
}

public static class AiGuards
{
    public static async Task EnsureReadyAsync(this IAiConsentService consent, AiAvailability availability, string userId, CancellationToken cancellationToken)
    {
        // Студентке техникалық себеп (API кілті, endpoint) көрсетілмейді — тек Admin AI мониторингінде.
        if (!availability.IsAvailable)
            throw BusinessRule.Violation(AiMessages.Unavailable);
        if (!await consent.HasConsentAsync(userId, cancellationToken))
            throw BusinessRule.Violation("AI функциясын пайдалану үшін алдымен AI деректерді өңдеу туралы ескертуді оқып, келісім беріңіз.");
    }
}
