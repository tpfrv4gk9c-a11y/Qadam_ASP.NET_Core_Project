using System.Text.Json.Nodes;
using Qadam.Models.AI;

namespace Qadam.Services.AI.Providers;

/// <summary>Provider-ге берілетін бір хабарлама. Рөлді тек сервер қояды ("system" тек prompt builder арқылы).</summary>
public sealed record AiChatMessage(string Role, string Content)
{
    public static AiChatMessage User(string content) => new("user", content);
    public static AiChatMessage Assistant(string content) => new("assistant", content);
}

/// <summary>Structured output үшін JSON Schema (strict mode: барлық өріс required, additionalProperties=false).</summary>
public sealed record AiJsonSchema(string Name, JsonObject Schema);

public sealed record AiRequest(AiFeature Feature, string SystemPrompt, IReadOnlyList<AiChatMessage> Messages, AiJsonSchema? Schema = null, int? MaxOutputTokens = null);

/// <summary>Token саны provider бермесе null — ойдан шығарылмайды.</summary>
public sealed record AiUsage(int? InputTokens, int? OutputTokens, int? TotalTokens)
{
    public static readonly AiUsage Unknown = new(null, null, null);
    public AiUsage Add(AiUsage other) => new(Sum(InputTokens, other.InputTokens), Sum(OutputTokens, other.OutputTokens), Sum(TotalTokens, other.TotalTokens));
    private static int? Sum(int? a, int? b) => a is null && b is null ? null : (a ?? 0) + (b ?? 0);
}

public sealed record AiResponse(string Content, AiUsage Usage, string Model, string? ProviderRequestId, int Attempts, long DurationMs);

/// <summary>
/// Provider қатесі. <see cref="Exception.Message"/> — тек санатқа сәйкес тұрақты қазақша мәтін:
/// provider жауабының денесі, API кілті немесе prompt ешқашан хабарға кірмейді.
/// </summary>
public sealed class AiProviderException(AiErrorCategory category, int? statusCode = null, TimeSpan? retryAfter = null, int attempts = 0)
    : Exception(DescribeForUser(category))
{
    public AiErrorCategory Category { get; } = category;
    public int? StatusCode { get; } = statusCode;
    public TimeSpan? RetryAfter { get; } = retryAfter;
    public int Attempts { get; } = attempts;

    public static string DescribeForUser(AiErrorCategory category) => category switch
    {
        AiErrorCategory.NotConfigured => "AI функциясы конфигурацияланбаған.",
        AiErrorCategory.RateLimited => "AI сервисі қазір көп сұраныс алуда. Біраздан кейін қайталап көріңіз.",
        AiErrorCategory.Timeout => "AI сервисі уақытында жауап бермеді. Қайталап көріңіз.",
        AiErrorCategory.Cancelled => "Сұраныс тоқтатылды.",
        AiErrorCategory.ProviderUnavailable or AiErrorCategory.Network => "AI сервисі уақытша қолжетімсіз. Қайталап көріңіз.",
        AiErrorCategory.Unauthorized or AiErrorCategory.Forbidden or AiErrorCategory.ModelUnavailable => "AI сервисінің баптауында қате бар. Әкімшіге хабарлаңыз.",
        AiErrorCategory.InvalidJson or AiErrorCategory.InvalidSchema or AiErrorCategory.Truncated or AiErrorCategory.EmptyResponse or AiErrorCategory.ValidationFailed
            => "AI жауабы тексеруден өтпеді, сондықтан көрсетілмеді. Қайталап көріңіз.",
        AiErrorCategory.PayloadTooLarge => "Сұраныс тым үлкен.",
        _ => "AI сұранысы орындалмады."
    };
}

/// <summary>Сыртқы AI provider-мен байланыс. Тек HTTP/протокол; оқу деректері мен валидация — application сервистерінде.</summary>
public interface IAiProvider
{
    string Name { get; }
    Task<AiResponse> CompleteAsync(AiRequest request, CancellationToken cancellationToken = default);
}
