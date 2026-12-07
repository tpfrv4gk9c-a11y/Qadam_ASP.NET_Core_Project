using System.ComponentModel.DataAnnotations;
using Qadam.Models.Assessment;
using Qadam.Models.Common;

namespace Qadam.Models.Learning;

public sealed class Topic : BaseEntity
{
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    [Required, MaxLength(180)] public string Title { get; set; } = string.Empty;
    [MaxLength(1000)] public string? Description { get; set; }
    public int Order { get; set; }
    public PublicationStatus Status { get; set; } = PublicationStatus.Draft;
    public ICollection<Resource> Resources { get; set; } = [];
    public ICollection<Test> Tests { get; set; } = [];
}
