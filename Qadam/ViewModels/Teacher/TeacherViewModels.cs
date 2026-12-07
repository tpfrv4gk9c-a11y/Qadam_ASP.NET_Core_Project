using Qadam.Models.Assessment;
using Qadam.Models.Common;

namespace Qadam.ViewModels.Teacher;

public sealed record TeacherCourseRow(int Id, string Title, string Slug, string Category, PublicationStatus Status, int Students, int Lessons, int Tests, int Assignments);

public sealed record CourseStudentRow(string FullName, string Email, DateTime EnrolledAt, decimal Progress, int Attempts, decimal? AveragePercent, int Submissions);

public sealed record PendingSubmissionRow(int SubmissionId, int AssignmentId, string AssignmentTitle, string CourseTitle, string StudentName, int Revision, DateTime SubmittedAt);

public sealed class TeacherDashboardViewModel
{
    public required IReadOnlyList<TeacherCourseRow> Courses { get; init; }
    public int Published => Courses.Count(x => x.Status == PublicationStatus.Published);
    public int Drafts => Courses.Count(x => x.Status == PublicationStatus.Draft);
    public int Students { get; init; }
    public int PendingCount { get; init; }
    public required IReadOnlyList<PendingSubmissionRow> Pending { get; init; }
    public required IReadOnlyList<TestAttempt> RecentAttempts { get; init; }
    public required IReadOnlyList<Submission> RecentGraded { get; init; }
    public decimal? AverageTestPercent { get; init; }
    /// <summary>Соңғы 30 күндік аналитика (ITeacherReportService, тек өз курстары).</summary>
    public Qadam.Services.Analytics.TeacherSummaryReport? Analytics { get; init; }
    /// <summary>Phase 03: оқу қиындықтары — тек DB агрегаты (AI емес, студенттердің AI чаттары қолданылмайды).</summary>
    public Qadam.Services.Analytics.TeacherDifficulties? Difficulties { get; init; }
}
