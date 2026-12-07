using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Data.Seed;
using Qadam.Options;

namespace Qadam.Infrastructure;

/// <summary>
/// Іске қосылу кезіндегі DB әрекеттері:
/// 1) ApplyMigrationsOnStartup=true болса migration қолдану (Development әдепкі);
/// 2) барлық ортада рөлдер мен (конфигурацияланса) Admin bootstrap;
/// 3) тек Development-та демо seed.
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
        if (app.Environment.IsDevelopment())
            await services.GetRequiredService<DevelopmentSeeder>().SeedAsync();
    }
}
