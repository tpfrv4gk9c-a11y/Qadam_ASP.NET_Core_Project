using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Qadam.Models.AI;
using Qadam.Options;

namespace Qadam.Services.AI.Providers;

/// <summary>
/// Groq Cloud (OpenAI-compatible) Chat Completions клиенті — typed HttpClient.
/// - Bearer кілт тек рұқсат етілген host-қа (redirect өшірулі, endpoint конфигурациядан, пайдаланушы өзгерте алмайды);
/// - жалпы timeout бюджеті барлық retry-ге ортақ; retry тек 429/5xx/желі қатесінде, exponential backoff + jitter;
/// - 400/401/403/404/413/422 қайталанбайды; жауап көлемі шектеулі; reasoning мәтіні сұралмайды (include_reasoning=false).
/// </summary>
public sealed class GroqAiProvider(HttpClient http, IOptions<AiOptions> options, IHostEnvironment environment, TimeProvider time, ILogger<GroqAiProvider> logger) : IAiProvider
{
    public string Name => "Groq";

    public async Task<AiResponse> CompleteAsync(AiRequest request, CancellationToken cancellationToken = default)
    {
        var o = options.Value;
        if (!o.HasApiKey || !o.IsEndpointAllowed(environment.IsEnvironment("Testing")))
            throw new AiProviderException(AiErrorCategory.NotConfigured);

        var endpoint = new Uri(new Uri(o.BaseUrl.EndsWith('/') ? o.BaseUrl : o.BaseUrl + "/"), "chat/completions");
        var body = BuildBody(request, o).ToJsonString();
        var stopwatch = Stopwatch.StartNew();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));

        for (var attempt = 1; ; attempt++)
        {
            AiProviderException failure;
            try
            {
                using var message = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.ApiKey);
                message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, budget.Token);
                var text = await ReadBoundedAsync(response.Content, o.MaxResponseBytes, attempt, budget.Token);
                if (response.IsSuccessStatusCode)
                    return Parse(text, o.Model, attempt, stopwatch.ElapsedMilliseconds);

                var retryAfter = RetryAfterOf(response);
                failure = new AiProviderException(Categorize(response.StatusCode), (int)response.StatusCode, retryAfter, attempt);
                logger.LogWarning("AI provider HTTP {Status} ({Category}), әрекет {Attempt}.", (int)response.StatusCode, failure.Category, attempt);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw new AiProviderException(AiErrorCategory.Cancelled, attempts: attempt);
            }
            catch (OperationCanceledException)
            {
                logger.LogWarning("AI provider timeout ({Seconds} с), әрекет {Attempt}.", o.TimeoutSeconds, attempt);
                throw new AiProviderException(AiErrorCategory.Timeout, attempts: attempt); // бюджет таусылды — қайталау жоқ
            }
            catch (HttpRequestException ex)
            {
                // Тек санат пен түр логқа жазылады (URL query/headers жоқ).
                logger.LogWarning("AI provider желі қатесі ({Error}), әрекет {Attempt}.", ex.HttpRequestError, attempt);
                failure = new AiProviderException(AiErrorCategory.Network, attempts: attempt);
            }

            if (!IsRetryable(failure, o) || attempt > o.MaxRetries) throw failure;
            await DelayAsync(attempt, failure.RetryAfter, o, budget.Token, cancellationToken);
        }
    }

    internal static JsonObject BuildBody(AiRequest request, AiOptions o)
    {
        var messages = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = request.SystemPrompt } };
        foreach (var m in request.Messages)
            messages.Add(new JsonObject { ["role"] = m.Role is "assistant" ? "assistant" : "user", ["content"] = m.Content });

        var body = new JsonObject
        {
            ["model"] = o.Model,
            ["messages"] = messages,
            ["max_completion_tokens"] = Math.Min(request.MaxOutputTokens ?? o.MaxOutputTokens, o.MaxOutputTokens),
            ["temperature"] = o.Temperature,
            ["stream"] = false
        };
        if (IsReasoningModel(o.Model))
        {
            body["include_reasoning"] = false; // reasoning мәтіні пайдаланушыға да, DB-ға да керек емес
            if (!string.IsNullOrWhiteSpace(o.ReasoningEffort)) body["reasoning_effort"] = o.ReasoningEffort;
        }
        if (request.Schema is not null)
        {
            body["response_format"] = o.StrictJsonSchema
                ? new JsonObject
                {
                    ["type"] = "json_schema",
                    ["json_schema"] = new JsonObject { ["name"] = request.Schema.Name, ["strict"] = true, ["schema"] = request.Schema.Schema.DeepClone() }
                }
                : new JsonObject { ["type"] = "json_object" };
        }
        return body;
    }

    internal static bool IsReasoningModel(string model) => model.Contains("gpt-oss", StringComparison.OrdinalIgnoreCase);

    private static AiResponse Parse(string text, string configuredModel, int attempts, long durationMs)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(text); }
        catch (JsonException) { throw new AiProviderException(AiErrorCategory.InvalidJson, 200, attempts: attempts); }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
                throw new AiProviderException(AiErrorCategory.EmptyResponse, 200, attempts: attempts);
            var choice = choices[0];
            var finish = choice.TryGetProperty("finish_reason", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null;
            string? content = null;
            if (choice.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object
                && message.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String)
                content = c.GetString();
            if (finish is "length") throw new AiProviderException(AiErrorCategory.Truncated, 200, attempts: attempts);
            if (string.IsNullOrWhiteSpace(content)) throw new AiProviderException(AiErrorCategory.EmptyResponse, 200, attempts: attempts);

            var usage = AiUsage.Unknown;
            if (root.TryGetProperty("usage", out var u) && u.ValueKind == JsonValueKind.Object)
                usage = new AiUsage(IntOrNull(u, "prompt_tokens"), IntOrNull(u, "completion_tokens"), IntOrNull(u, "total_tokens"));
            var model = root.TryGetProperty("model", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString()! : configuredModel;
            string? requestId = null;
            if (root.TryGetProperty("x_groq", out var xg) && xg.ValueKind == JsonValueKind.Object && xg.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                requestId = id.GetString();
            else if (root.TryGetProperty("id", out var rid) && rid.ValueKind == JsonValueKind.String)
                requestId = rid.GetString();
            return new AiResponse(content, usage, model.Length > 120 ? model[..120] : model, requestId is { Length: > 100 } ? requestId[..100] : requestId, attempts, durationMs);
        }
    }

    private static int? IntOrNull(JsonElement element, string name) =>
        element.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) && i >= 0 ? i : null;

    private static async Task<string> ReadBoundedAsync(HttpContent content, int maxBytes, int attempt, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > maxBytes) throw new AiProviderException(AiErrorCategory.PayloadTooLarge, attempts: attempt);
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes) throw new AiProviderException(AiErrorCategory.PayloadTooLarge, attempts: attempt);
            buffer.Write(chunk, 0, read);
        }
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    private static TimeSpan? RetryAfterOf(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta) return delta;
        if (header?.Date is { } date) return date - DateTimeOffset.UtcNow is var d && d > TimeSpan.Zero ? d : TimeSpan.Zero;
        return null;
    }

    internal static AiErrorCategory Categorize(HttpStatusCode status) => (int)status switch
    {
        400 or 422 => AiErrorCategory.InvalidRequest,
        401 => AiErrorCategory.Unauthorized,
        403 => AiErrorCategory.Forbidden,
        404 => AiErrorCategory.ModelUnavailable,
        413 => AiErrorCategory.PayloadTooLarge,
        429 or 498 => AiErrorCategory.RateLimited,
        500 or 502 or 503 or 504 => AiErrorCategory.ProviderUnavailable,
        _ => AiErrorCategory.Unknown
    };

    private static bool IsRetryable(AiProviderException failure, AiOptions o) => failure.Category switch
    {
        AiErrorCategory.ProviderUnavailable or AiErrorCategory.Network => true,
        AiErrorCategory.RateLimited => failure.RetryAfter is null || failure.RetryAfter <= TimeSpan.FromSeconds(o.MaxRetryAfterSeconds),
        _ => false
    };

    private async Task DelayAsync(int attempt, TimeSpan? retryAfter, AiOptions o, CancellationToken budget, CancellationToken caller)
    {
        var exponential = TimeSpan.FromMilliseconds(o.RetryBaseDelayMilliseconds * Math.Pow(2, attempt - 1));
        var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(0, Math.Max(1, o.RetryBaseDelayMilliseconds)));
        var delay = retryAfter is { } ra && ra > exponential ? ra : exponential + jitter;
        try { await Task.Delay(delay, time, budget); }
        catch (OperationCanceledException) when (caller.IsCancellationRequested) { throw new AiProviderException(AiErrorCategory.Cancelled, attempts: attempt); }
        catch (OperationCanceledException) { throw new AiProviderException(AiErrorCategory.Timeout, attempts: attempt); }
    }
}
