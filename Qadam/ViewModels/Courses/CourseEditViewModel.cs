using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Learning;

namespace Qadam.ViewModels.Courses;

public sealed class CourseEditViewModel
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Курс атауын енгізіңіз."), StringLength(180, MinimumLength = 3, ErrorMessage = "Атау 3–180 таңба болуы керек."), Display(Name = "Курс атауы")]
    public string Title { get; set; } = string.Empty;
    [Required(ErrorMessage = "Қысқаша сипаттама қажет."), StringLength(320, ErrorMessage = "Қысқаша сипаттама 320 таңбадан аспауы керек."), Display(Name = "Қысқаша сипаттама")]
    public string ShortDescription { get; set; } = string.Empty;
    [Required(ErrorMessage = "Толық сипаттама қажет."), StringLength(8000, ErrorMessage = "Сипаттама 8000 таңбадан аспауы керек."), Display(Name = "Толық сипаттама")]
    public string Description { get; set; } = string.Empty;
    [Range(1, int.MaxValue, ErrorMessage = "Санатты таңдаңыз."), Display(Name = "Санат")]
    public int CategoryId { get; set; }
    [Display(Name = "Деңгей")]
    public CourseDifficulty Difficulty { get; set; }
    [StringLength(260, ErrorMessage = "URL тым ұзын."), Display(Name = "Мұқаба суретінің URL-і (міндетті емес)")]
    public string? CoverImage { get; set; }
}

public sealed class CatalogQueryViewModel
{
    public const int PageSize = 9;
    [StringLength(100)] public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public CourseDifficulty? Difficulty { get; set; }
    public string Sort { get; set; } = "newest";
    public int Page { get; set; } = 1;
}

public sealed class CatalogItemViewModel
{
    public required Course Course { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string TeacherName { get; init; } = string.Empty;
    public int Topics { get; init; }
    public int Lessons { get; init; }
    public int Tests { get; init; }
    public int Students { get; init; }
}

public sealed class CatalogViewModel
{
    public required CatalogQueryViewModel Query { get; init; }
    public required IReadOnlyList<CatalogItemViewModel> Items { get; init; }
    public required IReadOnlyList<CourseCategory> Categories { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}

public sealed class CourseDetailsViewModel
{
    public required Course Course { get; init; }
    public bool IsEnrolled { get; init; }
    public int Tests { get; init; }
    public int Assignments { get; init; }
    public int Students { get; init; }
}

/// <summary>Басты бет: тек деректер базасындағы нақты жарияланған контент (жалған статистика жоқ).</summary>
public sealed class HomeViewModel
{
    public int Courses { get; init; }
    public int Lessons { get; init; }
    public int Tests { get; init; }
    public int Assignments { get; init; }
    public IReadOnlyList<CatalogItemViewModel> Featured { get; init; } = [];
}
