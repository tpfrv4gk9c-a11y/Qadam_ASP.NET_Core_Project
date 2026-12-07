using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.Models.Assessment;

public sealed class Question : BaseEntity
{
    public int TestId { get; set; }
    public Test Test { get; set; } = null!;
    [Required, MaxLength(3000)] public string Text { get; set; } = string.Empty;
    [MaxLength(3000)] public string? Explanation { get; set; }
    public QuestionType Type { get; set; }
    [Range(1, 100)] public int Points { get; set; } = 1;
    public int Order { get; set; }
    public ICollection<AnswerOption> Options { get; set; } = [];
}
