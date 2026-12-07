namespace Qadam.Services.Gamification;

/// <summary>XP марапат ережелерінің тұрақты кодтары (XpEvent.RuleCode) және ledger кілттері.</summary>
public static class XpRuleCodes
{
    public const string ResourceCompleted = "RESOURCE_COMPLETED";
    public const string TestFirstPass = "TEST_FIRST_PASS";
    public const string AssignmentPassed = "ASSIGNMENT_PASSED";
    public const string CourseCompleted = "COURSE_COMPLETED";

    public static readonly IReadOnlyList<string> All = [ResourceCompleted, TestFirstPass, AssignmentPassed, CourseCompleted];

    public static string SourceTypeFor(string ruleCode) => ruleCode switch
    {
        ResourceCompleted => "Resource",
        TestFirstPass => "Test",
        AssignmentPassed => "Assignment",
        CourseCompleted => "Course",
        _ => throw new ArgumentOutOfRangeException(nameof(ruleCode), ruleCode, null)
    };

    public static string ToDisplay(string ruleCode) => ruleCode switch
    {
        ResourceCompleted => "Материал аяқталды",
        TestFirstPass => "Тесттен алғаш рет өтті",
        AssignmentPassed => "Тапсырма сәтті бағаланды",
        CourseCompleted => "Курс аяқталды",
        _ => ruleCode
    };

    /// <summary>
    /// Детерминистік кілт: бір студент + бір ереже + бір логикалық дереккөз. Attempt/submission id-і емес,
    /// тест/тапсырма id-і қолданылады — қайта тапсыру немесе қайта бағалау жаңа XP бермейді.
    /// </summary>
    public static string Key(string ruleCode, string studentId, int sourceId) => $"xp:{ruleCode.ToLowerInvariant()}:{studentId}:{sourceId}";
}

/// <summary>Level формуласының жалғыз орны: барлық беттер осы есептеуді қолданады.</summary>
public readonly record struct LevelInfo(int TotalXp, int Level, int XpIntoLevel, int XpToNextLevel, int XpPerLevel)
{
    /// <summary>Level = 1 + floor(TotalXp / XpPerLevel); XpToNextLevel = Level × XpPerLevel − TotalXp; прогресс = TotalXp mod XpPerLevel.</summary>
    public static LevelInfo From(int totalXp, int xpPerLevel)
    {
        if (xpPerLevel <= 0) throw new ArgumentOutOfRangeException(nameof(xpPerLevel));
        var xp = Math.Max(0, totalXp);
        var level = 1 + xp / xpPerLevel;
        return new LevelInfo(xp, level, xp % xpPerLevel, level * xpPerLevel - xp, xpPerLevel);
    }

    public int ProgressPercent => (int)Math.Round(XpIntoLevel * 100m / XpPerLevel);
}
