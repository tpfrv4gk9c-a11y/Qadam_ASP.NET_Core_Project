using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.Assessment;

public sealed class TestAttempt : BaseEntity
{
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public int TestId { get; set; }
    public Test Test { get; set; } = null!;
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser Student { get; set; } = null!;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SubmittedAt { get; set; }
    public int EarnedPoints { get; set; }
    public int MaximumPoints { get; set; }
    public decimal Percentage { get; set; }
    public bool Passed { get; set; }
    public bool IsCompleted { get; set; }

    // Attempt басталған сәттегі тест параметрлері. Тест кейін өзгертілсе де нәтиже осы мәндермен есептеледі.
    [Required, MaxLength(180)] public string TestTitleSnapshot { get; set; } = string.Empty;
    public int PassingPercentageSnapshot { get; set; }
    public int TimeLimitMinutesSnapshot { get; set; }
    /// <summary>Сұрақтар мен жауап нұсқаларының JSON snapshot-ы (дұрыс жауаптарды қоса). Тек серверде қолданылады.</summary>
    [Required] public string QuestionsSnapshotJson { get; set; } = "[]";

    [NotMapped] public DateTime ExpiresAt => StartedAt.AddMinutes(TimeLimitMinutesSnapshot);

    public ICollection<AttemptAnswer> Answers { get; set; } = [];
}
