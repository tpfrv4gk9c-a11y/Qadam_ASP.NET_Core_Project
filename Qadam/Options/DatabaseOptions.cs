namespace Qadam.Options;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    /// <summary>true болса, іске қосылғанда pending migration-дар қолданылады (Development әдепкі). Production-да false ұсынылады.</summary>
    public bool ApplyMigrationsOnStartup { get; init; }
    /// <summary>false болса, startup кезінде ешқандай DB әрекеті (migration, рөлдер, seed) орындалмайды. Integration тесттер үшін.</summary>
    public bool RunStartupTasks { get; init; } = true;
}
