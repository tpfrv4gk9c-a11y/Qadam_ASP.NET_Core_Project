using System.ComponentModel.DataAnnotations;

namespace Qadam.ViewModels.Admin;

public sealed class CreateTeacherViewModel
{
    [Required(ErrorMessage = "Аты-жөнін енгізіңіз."), StringLength(160, MinimumLength = 2, ErrorMessage = "Аты-жөні 2–160 таңба."), Display(Name = "Толық аты-жөні")]
    public string FullName { get; set; } = string.Empty;
    [Required(ErrorMessage = "Email енгізіңіз."), EmailAddress(ErrorMessage = "Email форматы қате."), Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;
    [Required(ErrorMessage = "Бастапқы құпиясөз қажет."), DataType(DataType.Password), StringLength(100, MinimumLength = 8, ErrorMessage = "Құпиясөз кемінде 8 таңба."), Display(Name = "Бастапқы құпиясөз")]
    public string Password { get; set; } = string.Empty;
}

public sealed record AdminUserRow(string Id, string FullName, string Email, string Roles, bool IsActive, bool IsLockedOut, DateTime CreatedAt);

public sealed record AdminCourseRow(int Id, string Title, string Slug, string Teacher, Qadam.Models.Common.PublicationStatus Status, int Students, DateTime CreatedAt);

public sealed class AdminDashboardViewModel
{
    public int Users { get; init; }
    public int Students { get; init; }
    public int Teachers { get; init; }
    public int Courses { get; init; }
    public int PublishedCourses { get; init; }
    public int Enrollments { get; init; }
    public int Attempts { get; init; }
    public int Submissions { get; init; }
    public required IReadOnlyList<Qadam.Models.Analytics.AnalyticsEvent> RecentEvents { get; init; }
    public Qadam.Services.Analytics.AdminAnalytics? Analytics { get; init; }
}
