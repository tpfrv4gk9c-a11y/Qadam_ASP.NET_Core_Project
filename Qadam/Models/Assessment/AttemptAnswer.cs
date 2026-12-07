using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.Models.Assessment;

public sealed class AttemptAnswer : BaseEntity
{
    public int TestAttemptId { get; set; }
    public TestAttempt TestAttempt { get; set; } = null!;
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    public int? SelectedAnswerOptionId { get; set; }
    public AnswerOption? SelectedAnswerOption { get; set; }
    [Required, MaxLength(3000)] public string QuestionSnapshot { get; set; } = string.Empty;
    [MaxLength(1500)] public string? SelectedAnswerSnapshot { get; set; }
    [Required, MaxLength(1500)] public string CorrectAnswerSnapshot { get; set; } = string.Empty;
    [MaxLength(3000)] public string? ExplanationSnapshot { get; set; }
    public bool IsCorrect { get; set; }
    public int PointsAwarded { get; set; }
}
