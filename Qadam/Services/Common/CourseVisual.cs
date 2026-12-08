namespace Qadam.Services.Common;

/// <summary>
/// Курсты визуалды ажырату (түс + белгі): тек атау/slug бойынша анықталады, деректерге әсер етпейді.
/// Белгісіз курс — бейтарап «default» стилі және атаудың бас әріптері.
/// </summary>
public static class CourseVisual
{
    public sealed record Style(string Key, string Mark, string Icon);

    public static Style For(string? title, string? slug = null)
    {
        var text = $" {slug} {title} ".ToLowerInvariant();
        if (text.Contains("javascript") || text.Contains(" js ") || text.Contains("-js")) return new("js", "JS", "code");
        if (text.Contains("c++") || text.Contains("cpp") || text.Contains("c-plus")) return new("cpp", "C++", "terminal");
        if (text.Contains("python")) return new("python", "Py", "terminal");
        if (text.Contains("java")) return new("java", "Java", "layers");
        if (text.Contains("sql") || text.Contains("дерекқор")) return new("sql", "SQL", "database");
        if (text.Contains("html") || text.Contains("css") || text.Contains("веб")) return new("web", "</>", "globe");
        var words = (title ?? "Q").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var mark = string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
        return new("default", mark.Length == 0 ? "Q" : mark, "book");
    }
}
