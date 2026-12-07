using System.Globalization;
using System.Text;

namespace Qadam.Services.Analytics;

/// <summary>
/// Есеп метрикаларының бірден-бір формулалары (docs/analytics.md). Бөлгіш 0 болса — null ("дерек жоқ"), 0% емес.
/// <list type="bullet">
/// <item>PassRate = өткен аяқталған attempt / барлық аяқталған attempt × 100.</item>
/// <item>CourseCompletionRate = CourseCompletion жазбасы бар тіркелулер / барлық тіркелулер × 100.</item>
/// <item>AverageScore = аяқталған attempt-тердің EarnedPoints / MaximumPoints × 100 орташасы.</item>
/// <item>AverageProgress = тіркелулердің Phase 01 прогресс пайызының орташасы.</item>
/// <item>Белсенді студент = таңдалған кезеңде кемінде бір оқу әрекеті бар (материал аяқтау, тест жіберу, тапсырма жіберу).</item>
/// </list>
/// </summary>
public static class ReportMetrics
{
    public static double? Rate(int numerator, int denominator) =>
        denominator <= 0 ? null : Math.Round(numerator * 100.0 / denominator, 1);

    public static double? Average(IEnumerable<double> values)
    {
        var list = values as IReadOnlyCollection<double> ?? values.ToList();
        return list.Count == 0 ? null : Math.Round(list.Average(), 1);
    }

    public static double ScorePercent(int earned, int maximum) =>
        maximum <= 0 ? 0 : Math.Round(earned * 100.0 / maximum, 1);

    public static string Format(double? value, string suffix = "%") =>
        value is null ? "—" : value.Value.ToString("0.#", CultureInfo.InvariantCulture) + suffix;
}

/// <summary>
/// Excel-ге ыңғайлы CSV: UTF-8 BOM, CRLF, RFC 4180 escaping және formula injection-нан қорғаныс
/// (= + - @ TAB CR басталатын мәтін алдына апостроф қосылады).
/// </summary>
public static class CsvExport
{
    public const int MaxRows = 5000;

    public static byte[] Write(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)
    {
        var sb = new StringBuilder();
        AppendRow(sb, headers.Cast<object?>().ToList());
        foreach (var row in rows.Take(MaxRows)) AppendRow(sb, row);
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var result = new byte[preamble.Length + body.Length];
        preamble.CopyTo(result, 0);
        body.CopyTo(result, preamble.Length);
        return result;
    }

    public static string Cell(object? value)
    {
        var text = value switch
        {
            null => string.Empty,
            DateTime d => d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            double d => d.ToString("0.##", CultureInfo.InvariantCulture),
            decimal d => d.ToString("0.##", CultureInfo.InvariantCulture),
            bool b => b ? "иә" : "жоқ",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
        // Сандар (теріс сан да) формула емес — тек мәтіндік мәндер қорғалады.
        if (text.Length > 0 && value is string && "=+-@\t\r".Contains(text[0])) text = "'" + text;
        if (text.IndexOfAny([',', '"', '\n', '\r', ';']) >= 0) text = "\"" + text.Replace("\"", "\"\"") + "\"";
        return text;
    }

    private static void AppendRow(StringBuilder sb, IReadOnlyList<object?> row)
    {
        for (var i = 0; i < row.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(Cell(row[i]));
        }
        sb.Append("\r\n");
    }
}
