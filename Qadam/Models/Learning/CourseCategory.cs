using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.Models.Learning;

public sealed class CourseCategory : BaseEntity
{
    [Required, MaxLength(120)] public string Name { get; set; } = string.Empty;
    [Required, MaxLength(140)] public string Slug { get; set; } = string.Empty;
    public ICollection<Course> Courses { get; set; } = [];
}
