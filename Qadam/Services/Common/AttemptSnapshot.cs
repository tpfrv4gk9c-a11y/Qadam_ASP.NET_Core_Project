using System.Text.Json;
using Qadam.Models.Common;

namespace Qadam.Services.Common;

/// <summary>Attempt басталған сәттегі сұрақтың өзгермейтін көшірмесі.</summary>
public sealed record AttemptQuestionSnapshot(int QuestionId, int Order, string Text, string? Explanation, QuestionType Type, int Points, IReadOnlyList<AttemptOptionSnapshot> Options);

public sealed record AttemptOptionSnapshot(int OptionId, int Order, string Text, bool IsCorrect);

public static class AttemptSnapshotSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public static string Serialize(IReadOnlyList<AttemptQuestionSnapshot> questions) => JsonSerializer.Serialize(questions, Options);
    public static IReadOnlyList<AttemptQuestionSnapshot> Deserialize(string json) =>
        JsonSerializer.Deserialize<List<AttemptQuestionSnapshot>>(json, Options) ?? [];
}
