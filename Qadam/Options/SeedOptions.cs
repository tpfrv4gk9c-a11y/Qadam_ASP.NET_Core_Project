namespace Qadam.Options;

/// <summary>Тек Development демо деректері. Production-да қолданылмайды.</summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";
    public bool Enabled { get; init; }
    public string TeacherEmail { get; init; } = "teacher@qadam.local";
    /// <summary>User-secrets немесе env (Seed__TeacherPassword) арқылы беріледі. Source code-та сақталмайды.</summary>
    public string? TeacherPassword { get; init; }
    public string StudentEmail { get; init; } = "student@qadam.local";
    /// <summary>Берілсе, демо Student аккаунты құрылады (Seed__StudentPassword).</summary>
    public string? StudentPassword { get; init; }
}
