using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Identity;

namespace Qadam.Tests.Infrastructure;

/// <summary>
/// Оқшауланған integration-test хосты: әр factory өзінің уақытша SQLite файлын қолданады (dev/prod DB-ға тиіспейді).
/// </summary>
public class QadamWebFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"qadam-test-{Guid.NewGuid():N}.db");
    protected virtual string EnvironmentName => "Testing";
    protected virtual IDictionary<string, string?> Settings => new Dictionary<string, string?>
    {
        ["Database:RunStartupTasks"] = "false",
        ["Database:ApplyMigrationsOnStartup"] = "false",
        ["Seed:Enabled"] = "false",
        ["Security:SecurityStampValidationSeconds"] = "0",
        ["Security:AuthRateLimitPermits"] = "1000",
        ["Security:MaxFailedAccessAttempts"] = "5"
    };

    protected string DatabasePath => _databasePath;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.ConfigureLogging(logging => logging.ClearProviders().AddDebug());
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(Settings));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite($"Data Source={_databasePath}"));
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        InitializeDatabase(host.Services);
        return host;
    }

    protected virtual void InitializeDatabase(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.Migrate();
        foreach (var role in Roles.All)
            if (!db.Roles.Any(x => x.Name == role)) db.Roles.Add(new IdentityRole { Name = role, NormalizedName = role.ToUpperInvariant() });
        db.SaveChanges();
    }

    /// <summary>Тест пайдаланушысын UserManager арқылы құрады (құпиясөз хешталады).</summary>
    public async Task<ApplicationUser> CreateUserAsync(string email, string role, string password = TestUsers.Password, string? fullName = null)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = email, Email = email, FullName = fullName ?? email, EmailConfirmed = true };
        var result = await users.CreateAsync(user, password);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(x => x.Description)));
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        return user;
    }

    public async Task<T> WithDbAsync<T>(Func<ApplicationDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    public HttpClient CreateBrowserClient() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        TryDelete(_databasePath);
        TryDelete(_databasePath + "-shm");
        TryDelete(_databasePath + "-wal");
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

public static class TestUsers
{
    public const string Password = "Strong123!";
}
