using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Learning;

namespace Qadam.Models.Assessment;

public sealed class Assignment : BaseEntity
{
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int? TopicId { get; set; }
    public Topic? Topic { get; set; }
    [Required, MaxLength(180)] public string Title { get; set; } = string.Empty;
    [Required, MaxLength(5000)] public string Description { get; set; } = string.Empty;
    [MaxLength(5000)] public string? Instructions { get; set; }
    [Range(1, 1000)] public int MaxScore { get; set; } = 100;
    public DateTime? DueDate { get; set; }
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Draft;
    public ICollection<Submission> Submissions { get; set; } = [];
}
