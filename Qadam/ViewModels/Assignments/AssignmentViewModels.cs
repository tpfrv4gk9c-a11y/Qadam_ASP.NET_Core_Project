using System.ComponentModel.DataAnnotations;

namespace Qadam.ViewModels.Assignments;

public sealed class AssignmentInputModel
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Тапсырма атауын енгізіңіз."), StringLength(180, ErrorMessage = "Атау 180 таңбадан аспауы керек."), Display(Name = "Атауы")]
    public string Title { get; set; } = string.Empty;
    [Required(ErrorMessage = "Сипаттама қажет."), StringLength(5000, ErrorMessage = "Сипаттама 5000 таңбадан аспауы керек."), Display(Name = "Сипаттама")]
    public string Description { get; set; } = string.Empty;
    [StringLength(5000, ErrorMessage = "Нұсқаулық 5000 таңбадан аспауы керек."), Display(Name = "Нұсқаулық")]
    public string? Instructions { get; set; }
    [Display(Name = "Тақырып (міндетті емес)")]
    public int? TopicId { get; set; }
    [Range(1, 1000, ErrorMessage = "Максимум балл 1–1000 аралығында болуы керек."), Display(Name = "Максимум балл")]
    public int MaxScore { get; set; } = 100;
    [Display(Name = "Тапсыру мерзімі (UTC)")]
    public DateTime? DueDate { get; set; }
    [Display(Name = "Бірден жариялау")]
    public bool Publish { get; set; }
}

public sealed class SubmissionInputModel
{
    [Range(1, int.MaxValue)] public int AssignmentId { get; set; }
    [StringLength(12000, ErrorMessage = "Мәтіндік жауап 12000 таңбадан аспауы керек.")] public string? TextAnswer { get; set; }
    [StringLength(24000, ErrorMessage = "Код 24000 таңбадан аспауы керек.")] public string? CodeAnswer { get; set; }
    [Url(ErrorMessage = "Repository URL форматы қате."), StringLength(2048, ErrorMessage = "URL тым ұзын.")] public string? RepositoryUrl { get; set; }
}

public sealed class GradeInputModel
{
    [Range(1, int.MaxValue)] public int SubmissionId { get; set; }
    [Range(0, 1000, ErrorMessage = "Баға 0-ден кем болмауы керек.")] public int Score { get; set; }
    [StringLength(5000, ErrorMessage = "Пікір 5000 таңбадан аспауы керек.")] public string? Feedback { get; set; }
    public bool RevisionRequired { get; set; }
}
