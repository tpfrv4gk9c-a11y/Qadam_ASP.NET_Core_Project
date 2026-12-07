using System.ComponentModel.DataAnnotations;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.Learning;

public sealed class Course : BaseEntity
{
    [Required, MaxLength(180)] public string Title { get; set; } = string.Empty;
    [Required, MaxLength(200)] public string Slug { get; set; } = string.Empty;
    [Required, MaxLength(320)] public string ShortDescription { get; set; } = string.Empty;
    [Required, MaxLength(8000)] public string Description { get; set; } = string.Empty;
    public CourseDifficulty Difficulty { get; set; }
    public PublicationStatus Status { get; set; } = PublicationStatus.Draft;
    [MaxLength(260)] public string? CoverImage { get; set; }
    public int CategoryId { get; set; }
    public CourseCategory Category { get; set; } = null!;
    [Required] public string TeacherId { get; set; } = string.Empty;
    public ApplicationUser Teacher { get; set; } = null!;
    public DateTime? PublishedAt { get; set; }
    public ICollection<Topic> Topics { get; set; } = [];
    public ICollection<Enrollment> Enrollments { get; set; } = [];
    public ICollection<Test> Tests { get; set; } = [];
    public ICollection<Assignment> Assignments { get; set; } = [];
}
