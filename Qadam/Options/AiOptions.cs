using System.ComponentModel.DataAnnotations;

namespace Qadam.Options;

/// <summary>
/// AI баптаулары (appsettings.json → "Ai"). <see cref="ApiKey"/> ешқашан appsettings-ке жазылмайды:
/// тек user-secrets (`Ai:ApiKey`), environment variable (`Ai__ApiKey`) немесе production secret manager.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>AI функциялары қосулы ма. Өшірулі немесе кілт жоқ болса — LMS қалыпты жұмыс істейді, AI беттері «конфигурацияланбаған» күйін көрсетеді.</summary>
    public bool Enabled { get; init; }
    [Required, MaxLength(40)] public string Provider { get; init; } = "Groq";
    [Required] public string BaseUrl { get; init; } = "https://api.groq.com/openai/v1/";
    [Required, MaxLength(120)] public string Model { get; init; } = "openai/gpt-oss-120b";
    /// <summary>Құпия. Логқа, View-ге, қате хабарына шықпайды.</summary>
    public string? ApiKey { get; init; }

    /// <summary>Authorization header жіберуге рұқсат етілген host-тар (BaseUrl host-ы осы тізімде болуы керек).</summary>
    public string[] AllowedHosts { get; init; } = ["api.groq.com"];
    /// <summary>
    /// Тек "Testing" ортасында ескеріледі: http://localhost mock-серверіне (браузер E2E) рұқсат. Басқа ортада еленбейді.
    /// </summary>
    public bool AllowLocalhostForTesting { get; init; }

    [Range(5, 300)] public int TimeoutSeconds { get; init; } = 60;
    [Range(100, 16000)] public int MaxOutputTokens { get; init; } = 2500;
    [Range(1000, 60000)] public int MaxInputCharacters { get; init; } = 12000;
    /// <summary>gpt-oss модельдері үшін: low / medium / high. Бос болса жіберілмейді.</summary>
    [MaxLength(10)] public string? ReasoningEffort { get; init; } = "low";
    [Range(0, 2)] public double Temperature { get; init; } = 0.3;
    /// <summary>true — strict json_schema (Groq: gpt-oss қолдайды); false — json_object + серверлік валидация.</summary>
    public bool StrictJsonSchema { get; init; } = true;

    [Range(0, 3)] public int MaxRetries { get; init; } = 2;
    [Range(1, 60000)] public int RetryBaseDelayMilliseconds { get; init; } = 800;
    /// <summary>Retry-After осыдан ұзақ болса, қайталамай бірден «лимит» қатесі қайтарылады.</summary>
    [Range(1, 120)] public int MaxRetryAfterSeconds { get; init; } = 20;
    [Range(0, 2)] public int MaxRepairAttempts { get; init; } = 1;
    [Range(16_384, 4_194_304)] public int MaxResponseBytes { get; init; } = 1_048_576;

    // Квоталар (DB-да есептеледі; process restart айналып өте алмайды).
    [Range(1, 1000)] public int MaxRequestsPerMinute { get; init; } = 5;
    [Range(1, 10000)] public int MaxRequestsPerDay { get; init; } = 30;
    [Range(1000, 10_000_000)] public int DailyTokenBudgetPerUser { get; init; } = 120_000;
    [Range(1, 10)] public int MaxConcurrentRequestsPerUser { get; init; } = 1;
    [Range(1, 100)] public int MaxGlobalConcurrentRequests { get; init; } = 4;
    /// <summary>AI endpoint-теріне (кэш та) минутына рұқсат етілген POST саны — abuse қорғанысы (ASP.NET Core Rate Limiting).</summary>
    [Range(1, 1000)] public int EndpointRequestsPerMinute { get; init; } = 20;
    /// <summary>Осыдан ескі Pending резерв/талдау «Expired» деп саналады (restart/crash).</summary>
    [Range(1, 120)] public int PendingTimeoutMinutes { get; init; } = 5;

    // Функциялар шектері.
    [Range(1, 50)] public int MaxQuestionsPerAnalysis { get; init; } = 15;
    [Range(0, 10)] public int MaxReanalysisPerAttempt { get; init; } = 2;
    [Range(4, 40)] public int RecommendationCandidates { get; init; } = 12;
    [Range(1, 720)] public int RecommendationTtlHours { get; init; } = 72;
    [Range(2, 40)] public int TutorHistoryMessages { get; init; } = 10;
    [Range(100, 8000)] public int TutorMaxMessageCharacters { get; init; } = 2000;
    [Range(1, 200)] public int TutorMaxConversations { get; init; } = 50;

    /// <summary>Privacy notice нұсқасы — мәтін өзгерсе, келісім қайта сұралады.</summary>
    [Required, MaxLength(20)] public string ConsentVersion { get; init; } = "2026-12";

    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey) && !IsPlaceholderKey(ApiKey);

    private static readonly HashSet<string> Placeholders = new(StringComparer.Ordinal)
    {
        "GROQAPIKEY", "YOURGROQAPIKEY", "YOURAPIKEY", "APIKEY", "YOURKEY", "YOURGROQKEY", "KEY", "CHANGEME", "TODO", "XXX", "NONE", "NULL", "SECRET"
    };

    /// <summary>
    /// Құжаттамадағы үлгі мәндер (мысалы, «&lt;GROQ_API_KEY&gt;», «your_groq_api_key») нақты кілт ретінде қабылданбайды:
    /// олармен provider-ге сұраныс жіберілмейді, сайт «AI қолжетімсіз» күйінде жұмыс істейді.
    /// </summary>
    public static bool IsPlaceholderKey(string key)
    {
        var trimmed = key.Trim();
        if (trimmed.IndexOfAny(['<', '>', '{', '}', ' ']) >= 0) return true;
        var normalized = new string(trimmed.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        return normalized.Length == 0 || Placeholders.Contains(normalized);
    }

    /// <summary>BaseUrl қауіпсіз бе: HTTPS + рұқсат етілген host (Testing-те ғана localhost http).</summary>
    public bool IsEndpointAllowed(bool isTestingEnvironment)
    {
        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri)) return false;
        if (isTestingEnvironment && AllowLocalhostForTesting && uri.IsLoopback && uri.Scheme is "http" or "https") return true;
        return uri.Scheme == Uri.UriSchemeHttps && AllowedHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
    }
}
