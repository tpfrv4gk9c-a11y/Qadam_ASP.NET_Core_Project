using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Models.Identity;
using Qadam.Options;

namespace Qadam.Data.Identity;

/// <summary>
/// Production-қа қауіпсіз bootstrap: рөлдерді құрады және конфигурация берілсе ғана бірінші Admin-ді құрады.
/// Development демо seed-тен (DevelopmentSeeder) толық бөлек.
/// </summary>
public sealed class IdentityBootstrapper(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles,
    IOptions<BootstrapOptions> options,
    ILogger<IdentityBootstrapper> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        await EnsureRolesAsync();
        await EnsureAdminAsync(cancellationToken);
    }

    public async Task EnsureRolesAsync()
    {
        foreach (var role in Roles.All)
        {
            if (await roles.RoleExistsAsync(role)) continue;
            EnsureSucceeded(await roles.CreateAsync(new IdentityRole(role)), $"'{role}' рөлін құру");
            logger.LogInformation("Рөл құрылды: {Role}", role);
        }
    }

    private async Task EnsureAdminAsync(CancellationToken cancellationToken)
    {
        var config = options.Value;
        if (string.IsNullOrWhiteSpace(config.AdminEmail) || string.IsNullOrWhiteSpace(config.AdminPassword))
        {
            if ((await users.GetUsersInRoleAsync(Roles.Admin)).Count == 0)
                logger.LogWarning("Admin аккаунты жоқ. Bootstrap__AdminEmail және Bootstrap__AdminPassword (env немесе user-secrets) беріп, қосымшаны қайта іске қосыңыз.");
            return;
        }

        var email = config.AdminEmail.Trim();
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, FullName = config.AdminFullName, EmailConfirmed = true, CreatedAt = DateTime.UtcNow };
            EnsureSucceeded(await users.CreateAsync(user, config.AdminPassword), "Admin аккаунтын құру");
            db.UserProfiles.Add(new UserProfile { UserId = user.Id });
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Admin аккаунты құрылды: {Email}", email);
        }
        else if (!await users.HasPasswordAsync(user))
        {
            EnsureSucceeded(await users.AddPasswordAsync(user, config.AdminPassword), "Admin құпиясөзін орнату");
        }

        if (!await users.IsInRoleAsync(user, Roles.Admin))
        {
            EnsureSucceeded(await users.AddToRoleAsync(user, Roles.Admin), "Admin рөлін беру");
            logger.LogWarning("{Email} пайдаланушысына Admin рөлі берілді (Bootstrap конфигурациясы бойынша).", email);
        }
    }

    internal static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException($"{operation} сәтсіз: {string.Join("; ", result.Errors.Select(x => x.Description))}");
    }
}
