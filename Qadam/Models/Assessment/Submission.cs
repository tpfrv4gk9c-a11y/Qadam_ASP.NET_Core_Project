using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.Assessment;

public sealed class Submission : BaseEntity
{
    public int AssignmentId { get; set; }
    public Assignment Assignment { get; set; } = null!;
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser Student { get; set; } = null!;
    [MaxLength(12000)] public string? TextAnswer { get; set; }
    [MaxLength(24000)] public string? CodeAnswer { get; set; }
    [MaxLength(2048), Url] public string? RepositoryUrl { get; set; }
    public int Revision { get; set; } = 1;
    public SubmissionStatus Status { get; set; } = SubmissionStatus.Submitted;
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public int? Score { get; set; }
    [MaxLength(5000)] public string? Feedback { get; set; }
    public string? GradedById { get; set; }
    public ApplicationUser? GradedBy { get; set; }
    public DateTime? GradedAt { get; set; }
}
