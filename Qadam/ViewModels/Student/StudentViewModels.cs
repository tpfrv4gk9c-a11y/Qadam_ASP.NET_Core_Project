using Qadam.Models.Analytics;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Services.Gamification;

namespace Qadam.ViewModels.Student;

public sealed record StudentCourseProgress(int CourseId, string Title, string Slug, decimal Progress, DateTime EnrolledAt);

public sealed record PendingAssignment(int Id, string Title, string CourseTitle, DateTime? DueDate);

public sealed class StudentDashboardViewModel
{
    /// <summary>Phase 03: сақталған AI деректері (dashboard ашылғанда AI шақырылмайды).</summary>
    public Qadam.ViewModels.AI.DashboardAiViewModel? Ai { get; init; }
    public required IReadOnlyList<StudentCourseProgress> Courses { get; init; }
    public required IReadOnlyList<TestAttempt> RecentAttempts { get; init; }
    public required IReadOnlyList<Submission> RecentSubmissions { get; init; }
    public required IReadOnlyList<PendingAssignment> PendingAssignments { get; init; }
    public required IReadOnlyList<AnalyticsEvent> RecentEvents { get; init; }
    /// <summary>Аяқталған курстар — тарихи CourseCompletion жазбасы (мазмұн кейін өзгерсе де сақталады) немесе ағымдағы 100%.</summary>
    public IReadOnlySet<int> CompletedCourseIds { get; init; } = new HashSet<int>();
    public bool IsCompleted(StudentCourseProgress c) => CompletedCourseIds.Contains(c.CourseId) || c.Progress >= 100;
    public int CompletedCourses => Courses.Count(IsCompleted);
    public GamificationSummary? Gamification { get; init; }
    public NextAction? NextAction { get; init; }
    public int CompletedAttempts { get; init; }
    public int PassedAttempts { get; init; }
    public int CompletedResources { get; init; }
}

public sealed class LearningCourseViewModel
{
    public required Course Course { get; init; }
    public required ISet<int> CompletedResourceIds { get; init; }
    public decimal Progress { get; init; }
    public required IReadOnlyList<Test> Tests { get; init; }
    public required IReadOnlyList<Assignment> Assignments { get; init; }
    public required IReadOnlyDictionary<int, TestAttempt> BestAttempts { get; init; }
    public required IReadOnlyDictionary<int, Submission> LatestSubmissions { get; init; }
}

public sealed record ResourceNavItem(int Id, string Title);

/// <summary>Сабақ бетіндегі курс мазмұны (curriculum sidebar): тек жарияланған тақырыптар мен материалдар.</summary>
public sealed record CurriculumItem(int Id, string Title, ResourceType Type, bool Completed);
public sealed record CurriculumTopic(int Id, int Order, string Title, IReadOnlyList<CurriculumItem> Items);

public sealed class LessonViewModel
{
    public required Resource Resource { get; init; }
    public IReadOnlyList<CurriculumTopic> Curriculum { get; init; } = [];
    public ResourceNavItem? Previous { get; init; }
    public ResourceNavItem? Next { get; init; }
    public bool IsCompleted { get; init; }
    public decimal CourseProgress { get; init; }
    public int Position { get; init; }
    public int Total { get; init; }
}

public sealed class StudentAssignmentRow
{
    public required Assignment Assignment { get; init; }
    public Submission? Latest { get; init; }
}

public sealed class AssignmentDetailsViewModel
{
    public required Assignment Assignment { get; init; }
    public required IReadOnlyList<Submission> Submissions { get; init; }
    public bool CanSubmit { get; init; }
    public string? CannotSubmitReason { get; init; }
}
