namespace Qadam.Services.Common;

/// <summary>AnalyticsEvent.EventType мәндері. Phase 02 (XP/achievement) осы тұрақтыларға сүйенеді.</summary>
public static class AnalyticsEventTypes
{
    public const string CourseEnrolled = "CourseEnrolled";
    public const string ResourceCompleted = "ResourceCompleted";
    public const string TestCompleted = "TestCompleted";
    public const string TestPassed = "TestPassed";
    public const string AssignmentSubmitted = "AssignmentSubmitted";
    public const string AssignmentGraded = "AssignmentGraded";
    public const string TeacherCreated = "TeacherCreated";
    public const string UserLocked = "UserLocked";
    public const string UserUnlocked = "UserUnlocked";
    public const string CourseStatusChanged = "CourseStatusChanged";

    public static string ToDisplay(string eventType) => eventType switch
    {
        CourseEnrolled => "Курсқа тіркелді",
        ResourceCompleted => "Материалды аяқтады",
        TestCompleted => "Тест тапсырды (өтпеді)",
        TestPassed => "Тесттен өтті",
        AssignmentSubmitted => "Тапсырма жіберді",
        AssignmentGraded => "Тапсырма бағаланды",
        TeacherCreated => "Teacher аккаунты құрылды",
        UserLocked => "Пайдаланушы бұғатталды",
        UserUnlocked => "Пайдаланушы бұғаттан шықты",
        CourseStatusChanged => "Курс күйі өзгерді",
        _ => eventType
    };
}

/// <summary>
/// Идемпотентті EventKey форматы. Бір нақты оқу әрекеті үшін әрқашан бірдей кілт шығады,
/// AnalyticsEvents.EventKey бойынша unique index қайталануды болдырмайды.
/// </summary>
public static class AnalyticsEventKeys
{
    public static string CourseEnrolled(string studentId, int courseId) => $"course-enrolled:{studentId}:{courseId}";
    public static string ResourceCompleted(string studentId, int resourceId) => $"resource-completed:{studentId}:{resourceId}";
    public static string TestCompleted(int attemptId) => $"test-completed:{attemptId}";
    public static string AssignmentSubmitted(int assignmentId, string studentId, int revision) => $"assignment-submitted:{assignmentId}:{studentId}:r{revision}";
    public static string AssignmentGraded(int submissionId) => $"assignment-graded:{submissionId}";
    public static string Audit(string action) => $"audit:{action}:{Guid.NewGuid():N}";
}
