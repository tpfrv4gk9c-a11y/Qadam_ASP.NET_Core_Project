using System.Net;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>Login/Register POST сұраныстарына IP бойынша шектеу (brute-force-қа қарсы) нақты pipeline-да жұмыс істейді.</summary>
public sealed class RateLimitTests(RateLimitTests.StrictRateLimitFactory factory) : IClassFixture<RateLimitTests.StrictRateLimitFactory>
{
    public sealed class StrictRateLimitFactory : QadamWebFactory
    {
        protected override IDictionary<string, string?> Settings
        {
            get
            {
                var settings = base.Settings;
                settings["Security:AuthRateLimitPermits"] = "3";
                settings["Security:AuthRateLimitWindowMinutes"] = "5";
                return settings;
            }
        }
    }

    [Fact]
    public async Task LoginPosts_AboveLimit_Return429_WhileGetPagesStayAvailable()
    {
        var client = factory.CreateBrowserClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            statuses.Add((await client.LoginAsync($"nobody-{i}@test.local", "Wrong123A")).StatusCode);

        Assert.All(statuses.Take(3), s => Assert.Equal(HttpStatusCode.OK, s)); // форма қатемен қайта көрсетіледі
        Assert.All(statuses.Skip(3), s => Assert.Equal(HttpStatusCode.TooManyRequests, s));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Account/Login")).StatusCode); // GET шектелмейді
    }
}
