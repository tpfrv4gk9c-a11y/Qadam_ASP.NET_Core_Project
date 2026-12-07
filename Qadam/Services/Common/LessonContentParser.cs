namespace Qadam.Services.Common;

public enum LessonBlockKind { Heading, Paragraph, List, Code }

public sealed record LessonBlock(LessonBlockKind Kind, string Text, IReadOnlyList<string> Items, string? Language = null);

/// <summary>
/// Сабақ мәтінін қарапайым блоктарға бөледі: "## " тақырып, "- " тізім, ```lang ... ``` код, қалғаны абзац.
/// HTML мүлдем қолданылмайды — Razor барлық мәтінді encode етеді, сондықтан XSS мүмкін емес.
/// </summary>
public static class LessonContentParser
{
    public static IReadOnlyList<LessonBlock> Parse(string? content)
    {
        var blocks = new List<LessonBlock>();
        if (string.IsNullOrWhiteSpace(content)) return blocks;
        var lines = content.Replace("\r\n", "\n").Split('\n');
        var paragraph = new List<string>();
        var list = new List<string>();

        void Flush()
        {
            if (paragraph.Count > 0) { blocks.Add(new LessonBlock(LessonBlockKind.Paragraph, string.Join(" ", paragraph), [])); paragraph.Clear(); }
            if (list.Count > 0) { blocks.Add(new LessonBlock(LessonBlockKind.List, string.Empty, [.. list])); list.Clear(); }
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                Flush();
                var language = trimmed[3..].Trim();
                var code = new List<string>();
                for (i++; i < lines.Length && !lines[i].Trim().StartsWith("```", StringComparison.Ordinal); i++) code.Add(lines[i]);
                blocks.Add(new LessonBlock(LessonBlockKind.Code, string.Join("\n", code), [], string.IsNullOrEmpty(language) ? null : language));
                continue;
            }
            if (trimmed.Length == 0) { Flush(); continue; }
            if (trimmed.StartsWith("## ", StringComparison.Ordinal)) { Flush(); blocks.Add(new LessonBlock(LessonBlockKind.Heading, trimmed[3..].Trim(), [])); continue; }
            if (trimmed.StartsWith("- ", StringComparison.Ordinal))
            {
                if (paragraph.Count > 0) { blocks.Add(new LessonBlock(LessonBlockKind.Paragraph, string.Join(" ", paragraph), [])); paragraph.Clear(); }
                list.Add(trimmed[2..].Trim());
                continue;
            }
            if (list.Count > 0) Flush();
            paragraph.Add(trimmed);
        }
        Flush();
        return blocks;
    }
}
