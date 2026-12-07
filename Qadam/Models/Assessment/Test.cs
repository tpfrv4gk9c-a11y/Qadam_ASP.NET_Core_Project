using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Learning;

namespace Qadam.Models.Assessment;

public sealed class Test : BaseEntity
{
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int? TopicId { get; set; }
    public Topic? Topic { get; set; }
    [Required, MaxLength(180)] public string Title { get; set; } = string.Empty;
    [MaxLength(1500)] public string? Description { get; set; }
    [Range(0, 100)] public int PassingPercentage { get; set; } = 70;
    [Range(1, 240)] public int TimeLimitMinutes { get; set; } = 30;
    public PublicationStatus Status { get; set; } = PublicationStatus.Draft;
    public ICollection<Question> Questions { get; set; } = [];
    public ICollection<TestAttempt> Attempts { get; set; } = [];
}
