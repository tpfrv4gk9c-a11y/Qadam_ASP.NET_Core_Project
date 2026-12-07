using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Data.Seed;
using Qadam.Options;
using Qadam.Services.Gamification;

namespace Qadam.Infrastructure;

/// <summary>
/// Іске қосылу кезіндегі DB әрекеттері:
/// 1) ApplyMigrationsOnStartup=true болса migration қолдану (Development әдепкі);
/// 2) барлық ортада рөлдер мен (конфигурацияланса) Admin bootstrap;
/// 3) барлық ортада жетістіктер анықтамалығын синхрондау (idempotent upsert);
/// 4) тек Development-та демо seed;
/// 5) Gamification:ReconcileOnStartup=true болса XP reconciliation (әдепкі өшірулі; production-да рұқсатсыз қоспаңыз).
/// </summary>
public static class StartupTasks
{
    public static async Task RunAsync(WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        if (!options.RunStartupTasks) return;

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ApplicationDbContext>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("Qadam.Startup");

        if (options.ApplyMigrationsOnStartup) await db.Database.MigrateAsync();
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pending.Count > 0)
        {
            logger.LogWarning("Қолданылмаған migration бар ({Migrations}). 'dotnet ef database update' орындаңыз. Рөлдер мен seed өткізіліп жіберілді.", string.Join(", ", pending));
            return;
        }

        await services.GetRequiredService<IdentityBootstrapper>().RunAsync();
        var synced = await AchievementCatalog.SyncAsync(db);
        if (synced > 0) logger.LogInformation("Жетістіктер анықтамалығы жаңартылды: {Count} өзгеріс.", synced);
        if (app.Environment.IsDevelopment())
            await services.GetRequiredService<DevelopmentSeeder>().SeedAsync();

        // Phase 03: процесс қайта іске қосылды — орындалып жатқан AI сұранысы жоқ, сондықтан Pending резервтер/талдаулар Expired.
        var expired = await services.GetRequiredService<Qadam.Services.AI.Usage.IAiUsageService>().ExpireStaleAsync(all: true);
        if (expired > 0) logger.LogInformation("AI: {Count} аяқталмаған сұраныс Expired деп белгіленді.", expired);

        if (services.GetRequiredService<IOptions<GamificationOptions>>().Value.ReconcileOnStartup)
        {
            var report = await services.GetRequiredService<IXpReconciliationService>().ReconcileAsync();
            logger.LogInformation("Startup XP reconciliation: {Missing} жетіспеген жазба қосылды, {Skipped} курс аяқтау уақыты белгісіз болғандықтан өткізілді.",
                report.TotalMissing, report.SkippedCourseCompletionsUnknownTime);
        }
    }
}
