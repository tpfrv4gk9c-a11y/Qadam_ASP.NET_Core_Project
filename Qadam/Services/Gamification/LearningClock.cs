using Microsoft.Extensions.Options;
using Qadam.Options;

namespace Qadam.Services.Gamification;

/// <summary>
/// Оқу күнінің шекарасы. Барлық timestamp UTC сақталады; күнге айналдыру конфигурацияланған уақыт белдеуімен
/// (Gamification:TimeZoneId, MVP — UTC) жасалады. Тесттер TimeProvider-ді ауыстыра алады.
/// Болашақта пайдаланушы уақыт белдеуі қосылса, осы класқа TimeZoneInfo параметрін беру жеткілікті.
/// </summary>
public sealed class LearningClock(TimeProvider time, IOptions<GamificationOptions> options)
{
    private readonly TimeZoneInfo _zone = Resolve(options.Value.TimeZoneId);

    public static LearningClock CreateDefault() => new(TimeProvider.System, Microsoft.Extensions.Options.Options.Create(new GamificationOptions()));

    public TimeZoneInfo Zone => _zone;
    public string ZoneLabel => _zone == TimeZoneInfo.Utc ? "UTC" : _zone.Id;
    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;
    public DateOnly Today => ToLocalDate(UtcNow);

    public DateOnly ToLocalDate(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _zone));

    /// <summary>Жергілікті күннің басталу сәті (UTC).</summary>
    public DateTime StartOfDayUtc(DateOnly date) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified), _zone);

    /// <summary>Ағымдағы аптаның басы (дүйсенбі 00:00, жергілікті) UTC-де.</summary>
    public DateTime StartOfWeekUtc()
    {
        var today = Today;
        var offset = ((int)today.DayOfWeek + 6) % 7; // Дүйсенбі = 0
        return StartOfDayUtc(today.AddDays(-offset));
    }

    public static bool IsValidTimeZone(string? id)
    {
        try { Resolve(id ?? string.Empty); return true; }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { return false; }
    }

    private static TimeZoneInfo Resolve(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Equals("UTC", StringComparison.OrdinalIgnoreCase)) return TimeZoneInfo.Utc;
        return TimeZoneInfo.FindSystemTimeZoneById(id);
    }
}
