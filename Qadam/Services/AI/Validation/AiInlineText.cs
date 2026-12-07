using System.Text.RegularExpressions;

namespace Qadam.Services.AI.Validation;

public enum AiInlineKind { Text, Bold, Code }

public sealed record AiInlineSegment(string Text, AiInlineKind Kind);

/// <summary>
/// AI мәтініндегі шағын inline белгілеу: **қалың** және `код`. Тек сегменттерге бөледі — HTML құрмайды;
/// әр сегментті Razor HTML-encode етеді, сондықтан ішіндегі тегтер/скрипттер мәтін болып қалады.
/// </summary>
public static partial class AiInlineText
{
    public static IReadOnlyList<AiInlineSegment> Split(string? text)
    {
        var result = new List<AiInlineSegment>();
        if (string.IsNullOrEmpty(text)) return result;
        var last = 0;
        foreach (Match m in InlineRegex().Matches(text))
        {
            if (m.Index > last) result.Add(new(text[last..m.Index], AiInlineKind.Text));
            result.Add(m.Groups["code"].Success ? new(m.Groups["code"].Value, AiInlineKind.Code) : new(m.Groups["bold"].Value, AiInlineKind.Bold));
            last = m.Index + m.Length;
        }
        if (last < text.Length) result.Add(new(text[last..], AiInlineKind.Text));
        return result;
    }

    [GeneratedRegex(@"`(?<code>[^`\n]{1,200})`|\*\*(?<bold>[^*\n]{1,200})\*\*", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex InlineRegex();
}
