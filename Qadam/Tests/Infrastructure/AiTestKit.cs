using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Identity;
using Qadam.Models.Learning;
using Qadam.Services.AI.Providers;
using Qadam.Services.Interfaces;

namespace Qadam.Tests.Infrastructure;

/// <summary>
/// Тек автоматты тесттерге арналған fake AI provider: нақты AI емес, сыртқы желіге шықпайды.
/// Жауаптар тест сценарийімен беріледі; барлық сұраныстар тексеру үшін жазылады.
/// </summary>
public sealed class FakeAiProvider : IAiProvider
{
    private readonly ConcurrentQueue<Func<AiRequest, CancellationToken, Task<AiResponse>>> _script = new();
    public ConcurrentQueue<AiRequest> Requests { get; } = new();
    public Func<AiRequest, CancellationToken, Task<AiResponse>>? Default { get; set; }
    public string Name => "Groq";

    public void Reset()
    {
        _script.Clear();
        Requests.Clear();
        Default = null;
    }

    public void Respond(string content, int inTokens = 100, int outTokens = 50) =>
        _script.Enqueue((_, _) => Task.FromResult(Response(content, inTokens, outTokens)));

    public void Respond(Func<AiRequest, string> content) =>
        _script.Enqueue((r, _) => Task.FromResult(Response(content(r))));

    public void Fail(Models.AI.AiErrorCategory category, int attempts = 1) =>
        _script.Enqueue((_, _) => throw new AiProviderException(category, attempts: attempts));

    public void Enqueue(Func<AiRequest, CancellationToken, Task<AiResponse>> step) => _script.Enqueue(step);

    public static AiResponse Response(string content, int inTokens = 100, int outTokens = 50) =>
        new(content, new AiUsage(inTokens, outTokens, inTokens + outTokens), "openai/gpt-oss-120b", "req_fake", 1, 5);

    public Task<AiResponse> CompleteAsync(AiRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Enqueue(request);
        if (_script.TryDequeue(out var step)) return step(request, cancellationToken);
        if (Default is not null) return Default(request, cancellationToken);
        throw new InvalidOperationException("FakeAiProvider: күтілмеген AI сұранысы (сценарийде жауап жоқ).");
    }
}

/// <summary>AI қосулы Testing хосты: IAiProvider fake-пен ауыстырылады (жалған кілт тек тест конфигурациясында, нақты API-ға сұраныс жоқ).</summary>
public class AiWebFactory : QadamWebFactory
{
    public FakeAiProvider Provider { get; } = new();
    protected virtual IDictionary<string, string?> AiSettings => new Dictionary<string, string?>
    {
        ["Ai:Enabled"] = "true",
        ["Ai:ApiKey"] = "test-only-not-a-real-key",
        ["Ai:MaxRequestsPerMinute"] = "100",
        ["Ai:MaxRequestsPerDay"] = "100",
        ["Ai:EndpointRequestsPerMinute"] = "1000"
    };

    protected override IDictionary<string, string?> Settings
    {
        get
        {
            var settings = base.Settings;
            foreach (var (k, v) in AiSettings) settings[k] = v;
            return settings;
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAiProvider>();
            services.AddSingleton<IAiProvider>(Provider);
        });
    }

    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider);
    }

    public Task WithScopeAsync(Func<IServiceProvider, Task> action) => WithScopeAsync(async sp => { await action(sp); return 0; });
}

public sealed record AiScenario(string TeacherId, string StudentId, string StudentEmail, int CourseId, int TopicId, IReadOnlyList<int> ResourceIds, int TestId, IReadOnlyList<int> QuestionIds);

public static class AiSeed
{
    private static int _counter;

    /// <summary>Синтетикалық курс: 1 тақырып, 3 жарияланған сабақ, 3 сұрақты тест; студент тіркелген, келісім берілген (consent=true болса).</summary>
    public static async Task<AiScenario> CreateAsync(AiWebFactory factory, bool consent = true, string? studentEmail = null)
    {
        var n = Interlocked.Increment(ref _counter);
        var teacher = await factory.CreateUserAsync($"ai-teacher{n}-{Guid.NewGuid():N}@test.local", Roles.Teacher);
        var email = studentEmail ?? $"ai-student{n}-{Guid.NewGuid():N}@test.local";
        var student = await factory.CreateUserAsync(email, Roles.Student);
        return await factory.WithDbAsync(async db =>
        {
            var category = new CourseCategory { Name = $"AI Cat {n} {Guid.NewGuid():N}", Slug = $"ai-cat-{Guid.NewGuid():N}" };
            var course = new Course
            {
                Title = $"Python негіздері {n}", Slug = $"py-{Guid.NewGuid():N}", ShortDescription = "S", Description = "D", Category = category,
                TeacherId = teacher.Id, Status = PublicationStatus.Published, PublishedAt = DateTime.UtcNow
            };
            var topic = new Topic { Title = "Циклдер", Order = 1, Status = PublicationStatus.Published };
            for (var i = 1; i <= 3; i++)
                topic.Resources.Add(new Resource { Title = $"Сабақ {i}", Order = i, Type = ResourceType.TextLesson, Content = $"for циклі туралы мазмұн {i}", Status = PublicationStatus.Published, IsRequired = true });
            course.Topics.Add(topic);
            db.Courses.Add(course);
            await db.SaveChangesAsync();
            var test = new Test { CourseId = course.Id, TopicId = topic.Id, Title = "Циклдер тесті", Status = PublicationStatus.Published, PassingPercentage = 60, TimeLimitMinutes = 30 };
            for (var i = 1; i <= 3; i++)
            {
                var q = new Question { Text = $"Сұрақ {i}: range(3) нәтижесі?", Order = i, Points = 1, Explanation = $"Түсіндірме {i}" };
                q.Options.Add(new AnswerOption { Text = "0 1 2", IsCorrect = true, Order = 1 });
                q.Options.Add(new AnswerOption { Text = "1 2 3", IsCorrect = false, Order = 2 });
                test.Questions.Add(q);
            }
            db.Tests.Add(test);
            db.Enrollments.Add(new Enrollment { CourseId = course.Id, StudentId = student.Id });
            if (!db.UserProfiles.Any(x => x.UserId == student.Id)) db.UserProfiles.Add(new UserProfile { UserId = student.Id });
            await db.SaveChangesAsync();
            if (consent)
            {
                var profile = db.UserProfiles.Single(x => x.UserId == student.Id);
                profile.AiConsentAt = DateTime.UtcNow;
                profile.AiConsentVersion = "2026-12";
                await db.SaveChangesAsync();
            }
            return new AiScenario(teacher.Id, student.Id, email, course.Id, topic.Id, topic.Resources.OrderBy(r => r.Order).Select(r => r.Id).ToList(),
                test.Id, test.Questions.OrderBy(q => q.Order).Select(q => q.Id).ToList());
        });
    }

    /// <summary>Тест тапсыру: алғашқы <paramref name="correct"/> сұраққа дұрыс жауап.</summary>
    public static Task<TestAttempt> TakeTestAsync(AiWebFactory factory, AiScenario s, int correct, string? studentId = null) =>
        factory.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var tests = sp.GetRequiredService<ITestService>();
            var who = studentId ?? s.StudentId;
            var attempt = await tests.StartAsync(s.TestId, who);
            var questions = db.Questions.Where(x => x.TestId == s.TestId).OrderBy(x => x.Order)
                .Select(x => new { x.Id, Correct = x.Options.Single(o => o.IsCorrect).Id, Wrong = x.Options.First(o => !o.IsCorrect).Id }).ToList();
            var answers = questions.Select((q, i) => (q.Id, i < correct ? q.Correct : q.Wrong)).ToDictionary(x => x.Id, x => (int?)x.Item2);
            return await tests.SubmitAsync(attempt.PublicId, who, answers);
        });

    public static string AnalysisJson(IEnumerable<int> questionIds, IEnumerable<int>? resourceIds = null, string summary = "Циклдер тақырыбын қайталау керек.") =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            summary,
            weakTopics = new[] { new { topic = "Циклдер", reason = "range функциясы шатастырылды" } },
            mistakes = questionIds.Select(id => new
            {
                questionId = id, explanation = "range(3) 0-ден басталады.", correctConcept = "range(n) → 0..n-1", example = "for i in range(3): print(i)",
                recommendedResourceIds = (resourceIds ?? []).ToArray(), possibleQuestionIssue = (string?)null
            }).ToArray(),
            nextSteps = new[] { "Сабақ 1-ді қайта оқу" }
        });

    public static string RecommendationJson(params int[] resourceIds) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            summary = "Циклдерді бекіту ұсынылады.",
            recommendations = resourceIds.Select(id => new { resourceId = id, priority = "high", purpose = "new", reason = "Әлсіз тақырып", learningGoal = "for циклін меңгеру" }).ToArray()
        });

    public static string StudyPlanJson(int minutes, params int[] resourceIds) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            title = "7 күндік жоспар", summary = "Циклдерге назар",
            days = Enumerable.Range(1, 7).Select(d => new { day = d, title = $"Күн {d}", estimatedMinutes = minutes + 30, resourceIds = d <= resourceIds.Length ? new[] { resourceIds[d - 1] } : Array.Empty<int>(), goal = "Мақсат" }).ToArray()
        });
}

/// <summary>Groq HTTP-ін имитациялайтын stub handler (сыртқы желіге шықпайды).</summary>
public sealed class StubHandler(Func<HttpRequestMessage, int, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public StubHandler(Func<HttpRequestMessage, int, Task<HttpResponseMessage>> respond) : this((r, c, _) => respond(r, c)) { }

    private int _calls;
    public int Calls => _calls;
    public List<(HttpRequestMessage Request, string Body)> Seen { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var call = Interlocked.Increment(ref _calls);
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (Seen) Seen.Add((request, body));
        return await respond(request, call, cancellationToken);
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static string Completion(string content, string finish = "stop", bool usage = true) =>
        System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["id"] = "chatcmpl-1", ["model"] = "openai/gpt-oss-120b",
            ["choices"] = new[] { new { index = 0, finish_reason = finish, message = new { role = "assistant", content } } },
            ["usage"] = usage ? new { prompt_tokens = 120, completion_tokens = 30, total_tokens = 150 } : null,
            ["x_groq"] = new { id = "req_test_123" }
        });
}
