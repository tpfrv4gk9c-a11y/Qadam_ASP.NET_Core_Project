using Qadam.Services.Analytics;

namespace Qadam.ViewModels.Teacher;

/// <summary>Есеп бетінің ортақ бөлігі: сүзгі формасы қандай өрістерді көрсететіні және ағымдағы сүзгі мәндері.</summary>
public class ReportPage
{
    public required string Action { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required ReportScope Scope { get; init; }
    public required ReportFilter Filter { get; init; }
    /// <summary>Күн сүзгісі қай уақыт белгісіне қолданылатыны (бетте көрсетіледі).</summary>
    public required string DateNote { get; init; }
    public IReadOnlyList<(string Value, string Label)> Statuses { get; init; } = [];
    public IReadOnlyList<(string Value, string Label)> Sorts { get; init; } = [];
    public bool ShowTestFilter { get; init; }
    public bool ShowStudentFilter { get; init; } = true;
    public bool ShowSearch { get; init; } = true;
    public bool CsvAvailable { get; init; } = true;
    public string? PeriodLabel { get; init; }
}

public sealed class ReportPage<T> : ReportPage
{
    public required T Report { get; init; }
}
