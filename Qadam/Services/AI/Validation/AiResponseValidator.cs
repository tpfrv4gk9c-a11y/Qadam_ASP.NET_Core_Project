using System.Text.Json;
using System.Text.Json.Serialization;
using Qadam.Models.AI;
using Qadam.Services.AI.Providers;

namespace Qadam.Services.AI.Validation;

// Provider шығысының DTO-лары (strict: белгісіз өріс → қате; required өріс жоқ → қате).
public sealed record ErrorAnalysisOutput(string Summary, List<WeakTopicOutput> WeakTopics, List<MistakeOutput> Mistakes, List<string> NextSteps);
public sealed record WeakTopicOutput(string Topic, string Reason);
public sealed record MistakeOutput(int QuestionId, string Explanation, string CorrectConcept, string Example, List<int> RecommendedResourceIds, string? PossibleQuestionIssue);

public sealed record RecommendationOutput(string Summary, List<RecommendationItemOutput> Recommendations);
public sealed record RecommendationItemOutput(int ResourceId, string Priority, string Purpose, string Reason, string LearningGoal);

public sealed record StudyPlanOutput(string Title, string Summary, List<StudyPlanDayOutput> Days);
public sealed record StudyPlanDayOutput(int Day, string Title, int EstimatedMinutes, List<int> ResourceIds, string Goal);

/// <summary>Валидациядан өткен нәтиже және еленген (hallucinated/қайталанған) элементтер саны.</summary>
public sealed record Validated<T>(T Value, int DroppedItems);

public sealed class AiValidationException(AiErrorCategory category, string detail) : Exception(detail)
{
    public AiErrorCategory Category { get; } = category;
}

/// <summary>
/// AI жауабына сенбейміз: strict JSON парсинг (белгісіз өріс, жетіспейтін өріс, тип қатесі → <see cref="AiErrorCategory.InvalidSchema"/>),
/// содан кейін бизнес-валидация: ұзындық, массив көлемі, enum, ID-лер тек сервер берген жиыннан, қайталанбау, семантикалық сәйкестік.
/// Ойдан шығарылған ID-лер алынып тасталады; маңызды бөлік қалмаса — <see cref="AiErrorCategory.ValidationFailed"/>.
/// </summary>
public static class AiResponseValidator
{
    private static readonly JsonSerializerOptions Strict = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        NumberHandling = JsonNumberHandling.Strict
    };

    public static T Parse<T>(string content)
    {
        var json = content.Trim();
        // json_object режимінде кейбір модельдер ```json ... ``` орауы мүмкін.
        if (json.StartsWith("```", StringComparison.Ordinal))
        {
            var start = json.IndexOf('\n');
            var end = json.LastIndexOf("```", StringComparison.Ordinal);
            if (start > 0 && end > start) json = json[(start + 1)..end].Trim();
        }
        try
        {
            return JsonSerializer.Deserialize<T>(json, Strict) ?? throw new AiValidationException(AiErrorCategory.InvalidSchema, "null");
        }
        catch (JsonException ex)
        {
            var category = LooksLikeJson(json) ? AiErrorCategory.InvalidSchema : AiErrorCategory.InvalidJson;
            throw new AiValidationException(category, $"JSON schema сәйкес емес: {ex.Path}");
        }
    }

    private static bool LooksLikeJson(string json)
    {
        try { using var _ = JsonDocument.Parse(json); return true; }
        catch (JsonException) { return false; }
    }

    public static Validated<ErrorAnalysisOutput> ValidateErrorAnalysis(ErrorAnalysisOutput output, IReadOnlySet<int> incorrectQuestionIds, IReadOnlySet<int> materialIds)
    {
        var dropped = 0;
        var seen = new HashSet<int>();
        var mistakes = new List<MistakeOutput>();
        foreach (var m in output.Mistakes)
        {
            // Тек осы attempt-тегі қате сұрақтар; қайталанған id еленеді.
            if (!incorrectQuestionIds.Contains(m.QuestionId) || !seen.Add(m.QuestionId)) { dropped++; continue; }
            var resources = m.RecommendedResourceIds.Where(materialIds.Contains).Distinct().Take(3).ToList();
            dropped += m.RecommendedResourceIds.Count - resources.Count;
            mistakes.Add(m with
            {
                Explanation = Text(m.Explanation, 1500, "mistakes.explanation"),
                CorrectConcept = Text(m.CorrectConcept, 800, "mistakes.correctConcept"),
                Example = Text(m.Example, 1500, "mistakes.example", allowEmpty: true),
                RecommendedResourceIds = resources,
                PossibleQuestionIssue = string.IsNullOrWhiteSpace(m.PossibleQuestionIssue) ? null : Text(m.PossibleQuestionIssue, 400, "mistakes.possibleQuestionIssue")
            });
        }
        if (incorrectQuestionIds.Count > 0 && mistakes.Count == 0)
            throw new AiValidationException(AiErrorCategory.ValidationFailed, "Бірде-бір жарамды қате сұрақ талдауы жоқ.");
        if (output.WeakTopics.Count > 6 || output.NextSteps.Count is 0 or > 8)
            throw new AiValidationException(AiErrorCategory.ValidationFailed, "Массив көлемі шектен тыс.");
        var weakTopics = output.WeakTopics.Select(t => new WeakTopicOutput(Text(t.Topic, 120, "weakTopics.topic"), Text(t.Reason, 500, "weakTopics.reason")))
            .DistinctBy(t => t.Topic).Take(4).ToList();
        return new(new ErrorAnalysisOutput(Text(output.Summary, 1500, "summary"), weakTopics, mistakes,
            output.NextSteps.Select(s => Text(s, 300, "nextSteps")).Distinct().Take(5).ToList()), dropped);
    }

    /// <summary>purpose серверлік шындықпен тексеріледі: аяқталған материал — тек review, аяқталмаған — тек new (сәйкес келмесе түзетіледі).</summary>
    public static Validated<RecommendationOutput> ValidateRecommendations(RecommendationOutput output, IReadOnlyDictionary<int, bool> candidateCompleted)
    {
        var dropped = 0;
        var items = new List<RecommendationItemOutput>();
        var seen = new HashSet<int>();
        foreach (var r in output.Recommendations)
        {
            if (!candidateCompleted.TryGetValue(r.ResourceId, out var completed) || !seen.Add(r.ResourceId)) { dropped++; continue; }
            if (r.Priority is not ("high" or "medium" or "low")) throw new AiValidationException(AiErrorCategory.InvalidSchema, "priority enum");
            if (r.Purpose is not ("new" or "review")) throw new AiValidationException(AiErrorCategory.InvalidSchema, "purpose enum");
            items.Add(r with
            {
                Purpose = completed ? "review" : "new",
                Reason = Text(r.Reason, 600, "recommendations.reason"),
                LearningGoal = Text(r.LearningGoal, 300, "recommendations.learningGoal")
            });
            if (items.Count == 5) break;
        }
        if (items.Count == 0) throw new AiValidationException(AiErrorCategory.ValidationFailed, "Жарамды ұсыныс жоқ (барлық ID кандидаттардан тыс).");
        return new(new RecommendationOutput(Text(output.Summary, 800, "summary"), items), dropped);
    }

    public static Validated<StudyPlanOutput> ValidateStudyPlan(StudyPlanOutput output, IReadOnlySet<int> candidateIds, int minutesPerDay)
    {
        var dropped = 0;
        if (output.Days.Count != 7 || output.Days.Select(d => d.Day).Distinct().Count() != 7 || output.Days.Any(d => d.Day is < 1 or > 7))
            throw new AiValidationException(AiErrorCategory.ValidationFailed, "Жоспарда 1–7 күн әрқайсысы бір рет болуы керек.");
        var days = output.Days.OrderBy(d => d.Day).Select(d =>
        {
            var ids = d.ResourceIds.Where(candidateIds.Contains).Distinct().Take(4).ToList();
            dropped += d.ResourceIds.Count - ids.Count;
            // Күндік уақыт таңдалған шектен аспайды.
            return d with
            {
                Title = Text(d.Title, 180, "days.title"), Goal = Text(d.Goal, 500, "days.goal"),
                EstimatedMinutes = Math.Clamp(d.EstimatedMinutes, 5, minutesPerDay), ResourceIds = ids
            };
        }).ToList();
        if (days.All(d => d.ResourceIds.Count == 0) && candidateIds.Count > 0)
            throw new AiValidationException(AiErrorCategory.ValidationFailed, "Жоспарда жарамды материал жоқ.");
        return new(new StudyPlanOutput(Text(output.Title, 180, "title"), Text(output.Summary, 1000, "summary"), days), dropped);
    }

    private static string Text(string? value, int max, string field, bool allowEmpty = false)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 0 && !allowEmpty) throw new AiValidationException(AiErrorCategory.ValidationFailed, $"{field} бос.");
        // Шамалы асып кетсе қысқартамыз; тым ұзын болса — жарамсыз (repair).
        if (text.Length > max * 2) throw new AiValidationException(AiErrorCategory.ValidationFailed, $"{field} тым ұзын.");
        return text.Length <= max ? text : text[..max].TrimEnd() + "…";
    }
}
