namespace Qadam.Services.Common;

/// <summary>
/// Күтілетін бизнес-ереже қатесі (мысалы, мерзім өтті, жауап нұсқасы сұраққа тиесілі емес).
/// Сервис келісімшарты бойынша <see cref="InvalidOperationException"/> лақтырылады (бұрынғы тесттер нақты осы типті күтеді),
/// ал <see cref="Exception.Data"/> ішіндегі белгі оны жүйелік қателерден (мысалы, EF Core) ажыратады.
/// Мұндай қате пайдаланушыға қазақша хабар ретінде көрсетіледі, HTTP 500-ге айналмайды.
/// </summary>
public static class BusinessRule
{
    private const string Marker = "Qadam.BusinessRule";

    public static InvalidOperationException Violation(string message)
    {
        var exception = new InvalidOperationException(message);
        exception.Data[Marker] = true;
        return exception;
    }

    public static bool IsBusinessRule(this Exception exception) =>
        exception is InvalidOperationException && exception.Data.Contains(Marker);
}
