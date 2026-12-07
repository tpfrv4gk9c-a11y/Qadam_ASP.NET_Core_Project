using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Data.Seed;
using Qadam.Models.Common;
using Qadam.Models.Identity;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>
/// Development хост толық іске қосылады: migration-дар нақты қолданылады, bootstrap пен seed орындалады.
/// Құпиясөздер тек тест конфигурациясында (in-memory), source code-та емес.
/// </summary>
public sealed class SeededWebFactory : QadamWebFactory
{
    public const string AdminEmail = "admin@seed.test";
    public const string TeacherPassword = "Teacher123A";
    protected override string EnvironmentName => "Development";
    protected override IDictionary<string, string?> Settings => new Dictionary<string, string?>
    {
        ["Database:RunStartupTasks"] = "true",
        ["Database:ApplyMigrationsOnStartup"] = "true",
        ["Seed:Enabled"] = "true",
        ["Seed:TeacherPassword"] = TeacherPassword,
        ["Bootstrap:AdminEmail"] = AdminEmail,
        ["Bootstrap:AdminPassword"] = "Admin12345A",
        ["Security:AuthRateLimitPermits"] = "1000"
    };

    protected override void InitializeDatabase(IServiceProvider services) { }
}

public sealed class SeedAndBootstrapTests(SeededWebFactory factory) : IClassFixture<SeededWebFactory>
{
    [Fact]
    public async Task DevelopmentSeed_HasExpectedVolume_AndIsIdempotent()
    {
        _ = factory.CreateClient(); // хостты іске қосады (migration + bootstrap + seed)
        var before = await CountsAsync();
        Assert.Equal((6, 18, 36, 12, 60, 6), before);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<DevelopmentSeeder>().SeedAsync();
            await scope.ServiceProvider.GetRequiredService<IdentityBootstrapper>().RunAsync();
        }
        Assert.Equal(before, await CountsAsync());
        Assert.Equal(3, await factory.WithDbAsync(db => db.Roles.CountAsync()));
        Assert.Equal(2, await factory.WithDbAsync(db => db.Users.CountAsync())); // admin + teacher, қайталанбайды
    }

    [Fact]
    public async Task SeedContent_IsMeaningful_AndValidForPublishing()
    {
        _ = factory.CreateClient();
        await factory.WithDbAsync(async db =>
        {
            var resources = await db.Resources.Select(x => x.Content!).ToListAsync();
            Assert.Equal(36, resources.Distinct().Count()); // шаблонды қайталану жоқ
            Assert.All(resources, c => { Assert.Contains("## Түсіндірме", c); Assert.Contains("## Практикалық жаттығу", c); Assert.Contains("```", c); });
            var questions = await db.Questions.Include(x => x.Options).ToListAsync();
            Assert.Equal(60, questions.Select(x => x.Text).Distinct().Count());
            Assert.All(questions, q => Assert.Single(q.Options, o => o.IsCorrect));
            Assert.Contains(questions, q => q.Type == QuestionType.TrueFalse);
            Assert.DoesNotContain(questions, q => q.Text.Contains("термині осы курстың"));
            return true;
        });
    }

    [Fact]
    public async Task BootstrapAdmin_AndSeedTeacher_CanSignIn()
    {
        var client = factory.CreateBrowserClient();
        var admin = await client.LoginAsync(SeededWebFactory.AdminEmail, "Admin12345A");
        Assert.Equal("/Admin", admin.Location());
        await client.LogoutAsync();
        var teacher = await client.LoginAsync("teacher@qadam.local", SeededWebFactory.TeacherPassword);
        Assert.Equal("/Teacher", teacher.Location());
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True(await users.IsInRoleAsync((await users.FindByEmailAsync(SeededWebFactory.AdminEmail))!, Roles.Admin));
    }

    private Task<(int, int, int, int, int, int)> CountsAsync() => factory.WithDbAsync(async (ApplicationDbContext db) => (
        await db.Courses.CountAsync(), await db.Topics.CountAsync(), await db.Resources.CountAsync(),
        await db.Tests.CountAsync(), await db.Questions.CountAsync(), await db.Assignments.CountAsync()));
}
