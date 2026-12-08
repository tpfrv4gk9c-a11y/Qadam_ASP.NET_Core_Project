using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Qadam.Models.AI;
using Qadam.Options;
using Qadam.Services.AI.Providers;
using Qadam.Services.AI.Usage;
using Qadam.Data.Identity;
using Qadam.Models.Common;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>Соңғы шығарылым: AI кілтсіз/үлгі кілтпен жұмыс, Admin AI күйлері, интерфейс shell-і (тақырып, навигация), нақты XP көрсету.</summary>
public sealed class FinalReleaseUnitTests
{
    [Theory]
    [InlineData("<GROQ_API_KEY>")]
    [InlineData("your_groq_api_key")]
    [InlineData("GROQ_API_KEY")]
    [InlineData("{apiKey}")]
    [InlineData("changeme")]
    [InlineData("   ")]
    [InlineData("")]
    public void PlaceholderOrEmptyKeys_AreNotTreatedAsConfigured(string key) =>
        Assert.False(new AiOptions { ApiKey = key }.HasApiKey);

    [Theory]
    [InlineData("test-only-not-a-real-key")]
    [InlineData("gsk_TEST_ONLY_not_a_real_key_000000000000000")]
    public void RealLookingKeys_AreConfigured(string key) => Assert.True(new AiOptions { ApiKey = key }.HasApiKey);

    [Theory]
    [InlineData(false, false, null, AiErrorCategory.None, AiServiceState.Disabled)]
    [InlineData(true, false, null, AiErrorCategory.None, AiServiceState.NotConfigured)]
    [InlineData(true, true, null, AiErrorCategory.None, AiServiceState.ConfiguredNotVerified)]
    [InlineData(true, true, true, AiErrorCategory.None, AiServiceState.Available)]
    [InlineData(true, true, false, AiErrorCategory.Unauthorized, AiServiceState.InvalidCredentials)]
    [InlineData(true, true, false, AiErrorCategory.Forbidden, AiServiceState.InvalidCredentials)]
    [InlineData(true, true, false, AiErrorCategory.RateLimited, AiServiceState.RateLimited)]
    [InlineData(true, true, false, AiErrorCategory.ProviderUnavailable, AiServiceState.ProviderUnavailable)]
    [InlineData(true, true, false, AiErrorCategory.Timeout, AiServiceState.ProviderUnavailable)]
    [InlineData(true, true, false, AiErrorCategory.Network, AiServiceState.ProviderUnavailable)]
    [InlineData(true, true, false, AiErrorCategory.InvalidSchema, AiServiceState.Available)]
    public void AdminAiState_IsResolvedFromConfigurationAndLastRealProviderResult(bool enabled, bool configured, bool? lastOk, AiErrorCategory category, AiServiceState expected) =>
        Assert.Equal(expected, AiAdminService.ResolveState(enabled, configured, lastOk, category));
}

/// <summary>Үлгі (placeholder) кілт: сайт жұмыс істейді, AI «қолжетімсіз», provider-ге бірде-бір сұраныс жіберілмейді.</summary>
public sealed class PlaceholderKeyTests(PlaceholderKeyTests.PlaceholderFactory factory) : IClassFixture<PlaceholderKeyTests.PlaceholderFactory>
{
    public sealed class PlaceholderFactory : AiWebFactory
    {
        protected override IDictionary<string, string?> AiSettings => new Dictionary<string, string?> { ["Ai:Enabled"] = "true", ["Ai:ApiKey"] = "<PASTE_KEY_HERE>" };
    }

    private const string Unavailable = "Кешірім өтінеміз, жасанды интеллект (AI) қазір жұмыс істеп тұрған жоқ.";

    [Fact]
    public async Task ResultPage_ShowsResultsExplanationsAndUnavailableMessage_WithoutCallingProvider()
    {
        var s = await AiSeed.CreateAsync(factory);
        var attempt = await AiSeed.TakeTestAsync(factory, s, correct: 1);
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(s.StudentEmail);
        factory.Provider.Reset();

        var result = await client.GetStringAsync($"/Student/Tests/Result/{attempt.PublicId}");
        Assert.Contains(Unavailable, result);
        Assert.Contains("Дұрыс жауап:", result);
        Assert.Contains("Түсіндірме 2", result);
        Assert.Contains("33.33%", result);
        Assert.DoesNotContain("Қателерді AI арқылы талдау</button>", result);

        var tutor = await client.GetStringAsync("/Student/Tutor");
        Assert.Contains("id=\"tutor-message\"", tutor);
        Assert.Matches("<textarea[^>]*id=\"tutor-message\"[^>]*disabled", tutor);

        await client.PostFormAsync($"/Student/Ai/Analysis/{attempt.PublicId}", $"/Student/Ai/Analyze/{attempt.PublicId}", new Dictionary<string, string>());
        await client.PostFormAsync("/Student/Tutor", "/Student/Tutor/Send", new Dictionary<string, string> { ["message"] = "сәлем" });
        await client.PostFormAsync("/Student/Ai/Recommendations", "/Student/Ai/GenerateRecommendations", new Dictionary<string, string>());
        Assert.Empty(factory.Provider.Requests);
        Assert.Equal(0, await factory.WithDbAsync(db => db.AiUsageLogs.CountAsync()));
    }

    [Fact]
    public async Task TestTimer_UsesUtcServerTime_AndDoesNotLeakCorrectAnswers()
    {
        var s = await AiSeed.CreateAsync(factory);
        var attempt = await factory.WithScopeAsync(sp => sp.GetRequiredService<Qadam.Services.Interfaces.ITestService>().StartAsync(s.TestId, s.StudentId));
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(s.StudentEmail);
        var html = await client.GetStringAsync($"/Student/Tests/Take/{attempt.PublicId}");
        Assert.Matches("data-expires-at=\"[0-9T:.\\-]+Z\"", html);
        Assert.Matches("data-server-now=\"[0-9T:.\\-]+Z\"", html);
        Assert.DoesNotContain("IsCorrect", html);
        Assert.DoesNotContain("Түсіндірме 1", html);
    }

    [Fact]
    public async Task AdminAiPage_ShowsNotConfiguredState_WithoutKeyValue()
    {
        var admin = await factory.CreateUserAsync($"admin-{Guid.NewGuid():N}@test.local", Roles.Admin);
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(admin.Email!);
        var html = await client.GetStringAsync("/Admin/Ai");
        Assert.Contains(AiServiceState.NotConfigured.ToDisplay(), html);
        Assert.DoesNotContain("PASTE_KEY_HERE", html);
        Assert.DoesNotContain("бапталған (мәні көрсетілмейді)", html);
    }
}

/// <summary>Кілт конфигурацияда болса — AI қосылады (жаңа код жазусыз); провайдер тексерілмегенше Admin «тексерілмеген» деп көрсетеді.</summary>
public sealed class ConfiguredAiTests(AiWebFactory factory) : IClassFixture<AiWebFactory>
{
    [Fact]
    public async Task WithKey_AiPagesAreAvailable_AndAdminSeesConfiguredButNotVerified()
    {
        var s = await AiSeed.CreateAsync(factory);
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(s.StudentEmail);
        var hub = await client.GetStringAsync("/Student/Ai");
        Assert.DoesNotContain("Кешірім өтінеміз, жасанды интеллект (AI) қазір жұмыс істеп тұрған жоқ.", hub);
        Assert.Matches("<textarea[^>]*id=\"tutor-message\"(?![^>]*disabled)[^>]*>", await client.GetStringAsync("/Student/Tutor"));

        var admin = await factory.CreateUserAsync($"admin-{Guid.NewGuid():N}@test.local", Roles.Admin);
        var adminClient = factory.CreateBrowserClient();
        await adminClient.LoginOrFailAsync(admin.Email!);
        var html = await adminClient.GetStringAsync("/Admin/Ai");
        Assert.Contains(AiServiceState.ConfiguredNotVerified.ToDisplay(), html);
        Assert.DoesNotContain("test-only-not-a-real-key", html);
    }
}

/// <summary>Интерфейс shell-і, тақырып, mock provider-дің қалыпты сайтта қолданылмауы, нақты XP көрсету.</summary>
public sealed class ReleaseShellTests(QadamWebFactory factory) : IClassFixture<QadamWebFactory>
{
    [Fact]
    public void NormalSite_UsesRealGroqProvider_NotAMock()
    {
        using var scope = factory.Services.CreateScope();
        Assert.IsType<GroqAiProvider>(scope.ServiceProvider.GetRequiredService<IAiProvider>());
        Assert.False(scope.ServiceProvider.GetRequiredService<AiAvailability>().IsAvailable); // кілтсіз
    }

    [Fact]
    public async Task Pages_LoadThemeBeforeStyles_UseLocalFonts_AndOfferThemeToggle()
    {
        var client = factory.CreateBrowserClient();
        var response = await client.GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();
        var head = html[..html.IndexOf("</head>", StringComparison.Ordinal)];
        var themeInit = head.IndexOf("/js/theme-init.js", StringComparison.Ordinal);
        Assert.True(themeInit > 0 && themeInit < head.IndexOf("/css/tokens.css", StringComparison.Ordinal), "theme-init.js стильдерден бұрын жүктелуі керек");
        Assert.Contains("data-theme-toggle", html);
        Assert.DoesNotContain("fonts.googleapis.com", html);
        Assert.DoesNotContain("fonts.googleapis.com", response.Headers.GetValues("Content-Security-Policy").Single());
        foreach (var asset in new[] { "/js/theme-init.js", "/css/tokens.css", "/css/pages.css", "/css/ai.css", "/fonts/inter-cyrillic-ext-wght-normal.woff2" })
            Assert.Equal(System.Net.HttpStatusCode.OK, (await client.GetAsync(asset)).StatusCode);
    }

    [Theory]
    [InlineData(Roles.Student, "/Student", "/Student/Gamification/Leaderboard", "/Teacher/Reports")]
    [InlineData(Roles.Teacher, "/Teacher", "/Teacher/Reports", "/Admin/Users")]
    [InlineData(Roles.Admin, "/Admin", "/Admin/Ai", "/Student/Ai")]
    public async Task DashboardShell_ShowsOnlyRoleNavigation_WithThemeAndSidebarControls(string role, string home, string ownLink, string foreignLink)
    {
        var user = await factory.CreateUserAsync($"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.local", role, fullName: "Тест Пайдаланушы");
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(user.Email!);
        var html = await client.GetStringAsync(home);
        Assert.Contains($"href=\"{ownLink}\"", html);
        Assert.DoesNotContain($"href=\"{foreignLink}\"", html);
        Assert.Contains("data-sidebar-collapse", html);
        Assert.Contains("data-sidebar-open", html);
        Assert.Contains("data-theme-toggle", html);
        Assert.Contains("Тест Пайдаланушы", html);
        Assert.DoesNotContain("href=\"#\"", html);
    }

    [Fact]
    public async Task ErrorPages_AreLocalized_AndHideTechnicalDetails()
    {
        var client = factory.CreateBrowserClient();
        var notFound = await client.GetAsync("/no-such-page");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, notFound.StatusCode);
        var html = await notFound.Content.ReadAsStringAsync();
        Assert.Contains("Бет табылмады", html);
        Assert.DoesNotContain("Exception", html);
        Assert.DoesNotContain("StackTrace", html);
    }
}
