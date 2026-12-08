using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Qadam.Data.Identity;
using Qadam.Models.AI;
using Qadam.Services.AI.Recommendations;
using Qadam.Services.AI.Tutor;
using Qadam.Services.AI.Usage;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>AI endpoint-терінің HTTP қауіпсіздігі: CSRF, IDOR, рөлдер, XSS, dashboard-та AI шақырылмауы, admin беті.</summary>
public sealed class AiSecurityTests(AiWebFactory factory) : IClassFixture<AiWebFactory>
{
    private async Task<HttpClient> LoginAsync(string email)
    {
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(email);
        return client;
    }

    [Fact]
    public async Task AiPosts_RequireAntiforgeryToken()
    {
        var s = await AiSeed.CreateAsync(factory);
        var attempt = await AiSeed.TakeTestAsync(factory, s, correct: 0);
        var client = await LoginAsync(s.StudentEmail);
        factory.Provider.Reset();
        foreach (var path in new[] { $"/Student/Ai/Analyze/{attempt.PublicId}", "/Student/Ai/GenerateRecommendations", "/Student/Tutor/Send", "/Student/Ai/Consent" })
        {
            var response = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string> { ["message"] = "hi", ["grant"] = "true" }));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        Assert.Empty(factory.Provider.Requests);
    }

    [Fact]
    public async Task ForeignResources_AreNotFound_ViaHttp()
    {
        var owner = await AiSeed.CreateAsync(factory);
        var attacker = await AiSeed.CreateAsync(factory);
        var attempt = await AiSeed.TakeTestAsync(factory, owner, correct: 0);
        factory.Provider.Reset();
        factory.Provider.Respond("жауап");
        var conversation = await factory.WithScopeAsync(sp => sp.GetRequiredService<IAiTutorService>().SendAsync(owner.StudentId, null, "сұрақ"));
        factory.Provider.Respond(AiSeed.RecommendationJson(owner.ResourceIds[0]));
        await factory.WithScopeAsync(sp => sp.GetRequiredService<IAiRecommendationService>().GenerateAsync(owner.StudentId));
        var recId = await factory.WithDbAsync(db => db.Recommendations.Where(x => x.UserId == owner.StudentId).Select(x => x.Id).FirstAsync());
        factory.Provider.Reset();

        var client = await LoginAsync(attacker.StudentEmail);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Student/Ai/Analysis/{attempt.PublicId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Student/Tutor?id={conversation!.ConversationId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostFormAsync("/Student/Ai", $"/Student/Ai/Analyze/{attempt.PublicId}", new Dictionary<string, string>())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostFormAsync("/Student/Tutor", $"/Student/Tutor/Delete/{conversation.ConversationId}", new Dictionary<string, string>())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostFormAsync("/Student/Ai", $"/Student/Ai/DismissRecommendation/{recId}", new Dictionary<string, string>())).StatusCode);
        var open = await client.PostFormAsync("/Student/Ai", $"/Student/Ai/OpenRecommendation/{recId}", new Dictionary<string, string>());
        Assert.Equal("/Student/Ai/Recommendations", open.Location());
        // Overposting: conversationId бөтен болса, хабарлама сақталмайды
        var send = await client.PostFormAsync("/Student/Tutor", "/Student/Tutor/Send", new Dictionary<string, string> { ["conversationId"] = conversation.ConversationId.ToString(), ["message"] = "hack" });
        Assert.Equal(HttpStatusCode.NotFound, send.StatusCode);
        Assert.Empty(factory.Provider.Requests);
        Assert.Equal(2, await factory.WithDbAsync(db => db.AiMessages.CountAsync(x => x.ConversationId == conversation.ConversationId)));
        Assert.Equal(RecommendationStatus.Active, await factory.WithDbAsync(db => db.Recommendations.Where(x => x.Id == recId).Select(x => x.Status).SingleAsync()));
    }

    [Fact]
    public async Task CrossRole_AccessIsDenied()
    {
        var teacherEmail = $"ai-t-{Guid.NewGuid():N}@test.local";
        await factory.CreateUserAsync(teacherEmail, Roles.Teacher);
        var teacher = await LoginAsync(teacherEmail);
        Assert.Contains("/Account/AccessDenied", (await teacher.GetAsync("/Student/Ai")).Location());
        Assert.Contains("/Account/AccessDenied", (await teacher.GetAsync("/Student/Tutor")).Location());
        Assert.Contains("/Account/AccessDenied", (await teacher.GetAsync("/Admin/Ai")).Location());
        var s = await AiSeed.CreateAsync(factory);
        var student = await LoginAsync(s.StudentEmail);
        Assert.Contains("/Account/AccessDenied", (await student.GetAsync("/Admin/Ai")).Location());
        var anonymous = factory.CreateBrowserClient();
        Assert.Contains("/Account/Login", (await anonymous.GetAsync("/Student/Tutor")).Location());
    }

    [Fact]
    public async Task TutorAnswer_IsHtmlEncoded()
    {
        var s = await AiSeed.CreateAsync(factory);
        factory.Provider.Reset();
        factory.Provider.Respond("<script>alert('xss')</script> <img src=x onerror=alert(1)> [click](javascript:alert(1))");
        var result = await factory.WithScopeAsync(sp => sp.GetRequiredService<IAiTutorService>().SendAsync(s.StudentId, null, "<b>bold</b>"));
        var client = await LoginAsync(s.StudentEmail);
        var html = await client.GetStringAsync($"/Student/Tutor?id={result!.ConversationId}");
        Assert.DoesNotContain("<script>alert('xss')</script>", html);
        Assert.DoesNotContain("<img src=x", html);
        Assert.DoesNotContain("href=\"javascript:", html);
        Assert.DoesNotContain("<b>bold</b>", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public async Task Dashboard_And_AiPages_DoNotCallProvider()
    {
        var s = await AiSeed.CreateAsync(factory);
        var attempt = await AiSeed.TakeTestAsync(factory, s, correct: 0);
        var client = await LoginAsync(s.StudentEmail);
        factory.Provider.Reset();
        foreach (var path in new[] { "/Student/Dashboard", "/Student/Ai", "/Student/Ai/Recommendations", $"/Student/Ai/Analysis/{attempt.PublicId}", "/Student/Tutor", "/Student/Ai/StudyPlan", $"/Student/Tests/Result/{attempt.PublicId}" })
        {
            var response = await client.GetAsync(path);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path}: {response.StatusCode}");
        }
        Assert.Empty(factory.Provider.Requests);
        var dashboard = await client.GetStringAsync("/Student/Dashboard");
        Assert.Contains("AI көмекші", dashboard);
        Assert.Contains("Жүйелік ұсыным", dashboard);
    }

    [Fact]
    public async Task FullHttpFlow_ConsentAnalyzeRecommendTutor()
    {
        var s = await AiSeed.CreateAsync(factory, consent: false);
        var attempt = await AiSeed.TakeTestAsync(factory, s, correct: 1);
        var client = await LoginAsync(s.StudentEmail);
        factory.Provider.Reset();
        Assert.Contains("келісім", await client.GetStringAsync($"/Student/Ai/Analysis/{attempt.PublicId}"), StringComparison.OrdinalIgnoreCase);
        var consent = await client.PostFormAsync("/Student/Ai", "/Student/Ai/Consent", new Dictionary<string, string> { ["grant"] = "true", ["returnUrl"] = "https://evil.example/" });
        Assert.Equal("/Student/Ai", consent.Location()); // ашық redirect жоқ

        factory.Provider.Respond(AiSeed.AnalysisJson(s.QuestionIds.Skip(1), [s.ResourceIds[0]], summary: "Синтетикалық талдау қорытындысы"));
        var analyze = await client.PostFormAsync($"/Student/Ai/Analysis/{attempt.PublicId}", $"/Student/Ai/Analyze/{attempt.PublicId}", new Dictionary<string, string>());
        Assert.Equal($"/Student/Ai/Analysis/{attempt.PublicId}", analyze.Location());
        var page = await client.GetStringAsync($"/Student/Ai/Analysis/{attempt.PublicId}");
        Assert.Contains("Синтетикалық талдау қорытындысы", page);
        Assert.Contains("AI", page);
        Assert.Contains($"/Student/Learning/Resource/{s.ResourceIds[0]}", page);

        factory.Provider.Respond(AiSeed.RecommendationJson(s.ResourceIds[1]));
        var gen = await client.PostFormAsync("/Student/Ai/Recommendations", "/Student/Ai/GenerateRecommendations", new Dictionary<string, string> { ["returnUrl"] = "/Student/Dashboard" });
        Assert.Equal("/Student/Dashboard", gen.Location());
        Assert.Contains("Сабақ 2", await client.GetStringAsync("/Student/Dashboard"));

        factory.Provider.Respond("Python-да `for` циклі:\n```python\nfor i in range(3):\n    print(i)\n```");
        var send = await client.PostFormAsync("/Student/Tutor", "/Student/Tutor/Send", new Dictionary<string, string> { ["message"] = "for циклі деген не?" });
        Assert.Equal(HttpStatusCode.Redirect, send.StatusCode);
        var tutor = await client.GetStringAsync(send.Location()!);
        Assert.Contains("for циклі деген не?", tutor);
        Assert.Contains("print(i)", tutor);
        Assert.Contains("data-copy-code", tutor);
        Assert.Equal(3, factory.Provider.Requests.Count);
    }

    [Fact]
    public async Task AdminAiPage_ShowsAggregatesWithoutKeyOrContent()
    {
        var adminEmail = $"ai-admin-{Guid.NewGuid():N}@test.local";
        await factory.CreateUserAsync(adminEmail, Roles.Admin);
        var s = await AiSeed.CreateAsync(factory);
        factory.Provider.Reset();
        factory.Provider.Respond("ҚҰПИЯ_ЧАТ_МАЗМҰНЫ");
        await factory.WithScopeAsync(sp => sp.GetRequiredService<IAiTutorService>().SendAsync(s.StudentId, null, "ҚҰПИЯ_СҰРАҚ"));
        var admin = await LoginAsync(adminEmail);
        var html = await admin.GetStringAsync("/Admin/Ai");
        Assert.Contains("AI мониторинг", html);
        Assert.DoesNotContain("test-only-not-a-real-key", html);
        Assert.DoesNotContain("ҚҰПИЯ_ЧАТ_МАЗМҰНЫ", html);
        Assert.DoesNotContain("ҚҰПИЯ_СҰРАҚ", html);

        factory.Provider.Respond("OK");
        var check = await admin.PostFormAsync("/Admin/Ai", "/Admin/Ai/Check", new Dictionary<string, string>());
        Assert.Equal("/Admin/Ai", check.Location());
        Assert.Contains("сәтті", await admin.GetStringAsync("/Admin/Ai"));
    }
}

/// <summary>Квота: төмен лимиттер, DB-дағы есеп, атомарлы резерв.</summary>
public sealed class AiQuotaTests(AiQuotaTests.LowQuotaFactory factory) : IClassFixture<AiQuotaTests.LowQuotaFactory>
{
    public sealed class LowQuotaFactory : AiWebFactory
    {
        protected override IDictionary<string, string?> AiSettings => new Dictionary<string, string?>
        {
            ["Ai:Enabled"] = "true", ["Ai:ApiKey"] = "test-only-not-a-real-key",
            ["Ai:MaxRequestsPerMinute"] = "3", ["Ai:MaxRequestsPerDay"] = "4", ["Ai:EndpointRequestsPerMinute"] = "1000",
            ["Ai:MaxGlobalConcurrentRequests"] = "2", ["Ai:DailyTokenBudgetPerUser"] = "1000"
        };
    }

    private Task<int> Reserve(string userId) => factory.WithScopeAsync(sp => sp.GetRequiredService<IAiUsageService>().ReserveAsync(userId, AiFeature.Tutor));
    private Task Complete(int id, int tokens = 10) => factory.WithScopeAsync(sp => sp.GetRequiredService<IAiUsageService>()
        .CompleteAsync(id, FakeAiProvider.Response("x", tokens, 0), new Services.AI.Providers.AiUsage(tokens, 0, tokens)));

    [Fact]
    public async Task UserConcurrency_PerMinute_AndNoProviderFailuresDoNotCount()
    {
        var s = await AiSeed.CreateAsync(factory);
        var first = await Reserve(s.StudentId);
        var ex = await BusinessAssert.AssertBusinessRuleAsync(() => Reserve(s.StudentId));
        Assert.Equal(AiQuotaRejection.UserConcurrency, AiQuota.ReasonOf(ex));
        await Complete(first);
        // Provider-ге жетпеген сұраныс (attempts=0) квотаға есептелмейді
        var notSent = await Reserve(s.StudentId);
        await factory.WithScopeAsync(sp => sp.GetRequiredService<IAiUsageService>().FailAsync(notSent, AiErrorCategory.NotConfigured, 0, 0));
        await Complete(await Reserve(s.StudentId));
        await Complete(await Reserve(s.StudentId));
        ex = await BusinessAssert.AssertBusinessRuleAsync(() => Reserve(s.StudentId));
        Assert.Equal(AiQuotaRejection.PerMinute, AiQuota.ReasonOf(ex));
        var quota = await factory.WithScopeAsync(sp => sp.GetRequiredService<IAiUsageService>().GetQuotaAsync(s.StudentId));
        Assert.Equal(3, quota.UsedToday);
    }

    [Fact]
    public async Task DailyLimit_And_TokenBudget_ArePersistedInDatabase()
    {
        var s = await AiSeed.CreateAsync(factory);
        // Минуттық лимиттен тыс күндік лимит: ескі жазбаларды 2 минут бұрын деп белгілейміз
        for (var i = 0; i < 4; i++)
        {
            await Complete(await Reserve(s.StudentId), tokens: 10);
            await factory.WithDbAsync(db => db.AiUsageLogs.Where(x => x.UserId == s.StudentId)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.StartedAt, x => x.StartedAt.AddMinutes(-2))));
        }
        var ex = await BusinessAssert.AssertBusinessRuleAsync(() => Reserve(s.StudentId));
        Assert.Equal(AiQuotaRejection.Daily, AiQuota.ReasonOf(ex));

        var t = await AiSeed.CreateAsync(factory);
        await Complete(await Reserve(t.StudentId), tokens: 1000);
        ex = await BusinessAssert.AssertBusinessRuleAsync(() => Reserve(t.StudentId));
        Assert.Equal(AiQuotaRejection.TokenBudget, AiQuota.ReasonOf(ex));
    }

    [Fact]
    public async Task ParallelReservations_NeverExceedGlobalConcurrency()
    {
        var users = new List<string>();
        for (var i = 0; i < 5; i++) users.Add((await AiSeed.CreateAsync(factory)).StudentId);
        var results = await Task.WhenAll(users.Select(u => Task.Run(async () =>
        {
            try { return (int?)await Reserve(u); }
            catch (InvalidOperationException) { return null; }
        })));
        Assert.Equal(2, results.Count(x => x is not null));
        foreach (var id in results.Where(x => x is not null)) await Complete(id!.Value);
    }

    [Fact]
    public async Task StalePending_IsExpired_AndReleasesConcurrency()
    {
        var s = await AiSeed.CreateAsync(factory);
        await Reserve(s.StudentId);
        await factory.WithDbAsync(db => db.AiUsageLogs.Where(x => x.UserId == s.StudentId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.StartedAt, x => x.StartedAt.AddMinutes(-30))));
        var id = await Reserve(s.StudentId);
        Assert.Equal(AiUsageStatus.Expired, await factory.WithDbAsync(db => db.AiUsageLogs.Where(x => x.UserId == s.StudentId).OrderBy(x => x.Id).Select(x => x.Status).FirstAsync()));
        await Complete(id);
    }
}

/// <summary>AI өшірулі/кілтсіз: беттер қалыпты ашылады, AI әрекеттері түсінікті хабармен бұғатталады, provider шақырылмайды.</summary>
public sealed class AiDisabledTests(AiDisabledTests.NoKeyFactory factory) : IClassFixture<AiDisabledTests.NoKeyFactory>
{
    public sealed class NoKeyFactory : AiWebFactory
    {
        protected override IDictionary<string, string?> AiSettings => new Dictionary<string, string?> { ["Ai:Enabled"] = "true", ["Ai:ApiKey"] = "" };
    }

    [Fact]
    public async Task WithoutKey_PagesWork_AiActionsAreRefused_AndSystemRecommendationsRemain()
    {
        var s = await AiSeed.CreateAsync(factory);
        var attempt = await AiSeed.TakeTestAsync(factory, s, correct: 0);
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(s.StudentEmail);
        factory.Provider.Reset();
        foreach (var path in new[] { "/Student/Dashboard", "/Student/Ai", "/Student/Ai/Recommendations", $"/Student/Ai/Analysis/{attempt.PublicId}", "/Student/Tutor", "/Student/Ai/StudyPlan" })
        {
            var html = await client.GetStringAsync(path);
            // Бірыңғай «AI қолжетімсіз» компоненті: барлық AI беттерінде және dashboard-та; техникалық себеп студентке көрсетілмейді.
            Assert.True(html.Contains("Кешірім өтінеміз, жасанды интеллект (AI) қазір жұмыс істеп тұрған жоқ."), path);
            Assert.True(html.Contains("AI қызметі уақытша қолжетімсіз. Платформаның қалған мүмкіндіктерін пайдалана аласыз."), path);
            Assert.False(html.Contains("API кілті") || html.Contains("Ai:Enabled"), path);
        }
        Assert.Contains("Жүйелік ұсыным", await client.GetStringAsync("/Student/Ai/Recommendations"));
        await client.PostFormAsync($"/Student/Ai/Analysis/{attempt.PublicId}", $"/Student/Ai/Analyze/{attempt.PublicId}", new Dictionary<string, string>());
        await client.PostFormAsync("/Student/Tutor", "/Student/Tutor/Send", new Dictionary<string, string> { ["message"] = "сәлем" });
        Assert.Empty(factory.Provider.Requests);
        Assert.Equal(0, await factory.WithDbAsync(db => db.AiUsageLogs.CountAsync(x => x.UserId == s.StudentId)));
        Assert.Equal(0, await factory.WithDbAsync(db => db.AiMessages.CountAsync(x => x.Conversation.UserId == s.StudentId)));
    }
}
