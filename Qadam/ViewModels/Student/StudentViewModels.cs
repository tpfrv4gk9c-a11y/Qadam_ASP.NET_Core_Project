using Qadam.Models.Analytics;
using Qadam.Models.Assessment;
using Qadam.Models.Learning;

namespace Qadam.ViewModels.Student;

public sealed record StudentCourseProgress(int CourseId, string Title, string Slug, decimal Progress, DateTime EnrolledAt);

public sealed record PendingAssignment(int Id, string Title, string CourseTitle, DateTime? DueDate);

public sealed class StudentDashboardViewModel
{
    public required IReadOnlyList<StudentCourseProgress> Courses { get; init; }
    public required IReadOnlyList<TestAttempt> RecentAttempts { get; init; }
    public required IReadOnlyList<Submission> RecentSubmissions { get; init; }
    public required IReadOnlyList<PendingAssignment> PendingAssignments { get; init; }
    public required IReadOnlyList<AnalyticsEvent> RecentEvents { get; init; }
    public int CompletedCourses => Courses.Count(x => x.Progress >= 100);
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

public sealed class LessonViewModel
{
    public required Resource Resource { get; init; }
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
