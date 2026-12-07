using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.Models.Assessment;

public sealed class AnswerOption : BaseEntity
{
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    [Required, MaxLength(1500)] public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public int Order { get; set; }
}
