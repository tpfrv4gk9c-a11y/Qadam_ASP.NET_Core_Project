using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Qadam.Models.Identity;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

public sealed partial class AuthenticationIntegrationTests : IClassFixture<QadamWebFactory>
{
    private readonly QadamWebFactory _factory;
    public AuthenticationIntegrationTests(QadamWebFactory factory) => _factory = factory;

    [Fact]
    public async Task PublicRegistration_CreatesStudentOnly_AndDuplicateEmailIsRejected()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = await Token(client, "/Account/Register");
        var data = new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["FullName"] = "Test Student", ["Email"] = "new@student.test", ["Password"] = "Strong123!", ["ConfirmPassword"] = "Strong123!" };
        var response = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(data)); Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = _factory.Services.CreateScope(); var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); var user = await manager.FindByEmailAsync("new@student.test"); Assert.NotNull(user);
        var roles = await manager.GetRolesAsync(user!); Assert.Equal(["Student"], roles);
        var duplicateToken = await Token(client, "/Account/Register"); data["__RequestVerificationToken"] = duplicateToken;
        var duplicate = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(data)); Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
    }

    [Fact]
    public async Task UnsafePostWithoutAntiforgery_IsRejected()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousTeacherDashboard_RedirectsToLogin()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/Teacher/Dashboard"); Assert.Equal(HttpStatusCode.Redirect, response.StatusCode); Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString);
    }

    private static async Task<string> Token(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path); var match = AntiforgeryRegex().Match(html); Assert.True(match.Success); return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryRegex();
}
