using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.ViewModels.Tests;

public sealed class TestInputModel
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Тест атауын енгізіңіз."), StringLength(180, ErrorMessage = "Атау 180 таңбадан аспауы керек."), Display(Name = "Атауы")]
    public string Title { get; set; } = string.Empty;
    [StringLength(1500, ErrorMessage = "Сипаттама 1500 таңбадан аспауы керек."), Display(Name = "Сипаттама")]
    public string? Description { get; set; }
    [Display(Name = "Тақырып (міндетті емес)")]
    public int? TopicId { get; set; }
    [Range(0, 100, ErrorMessage = "Өту балы 0–100% аралығында болуы керек."), Display(Name = "Өту балы, %")]
    public int PassingPercentage { get; set; } = 70;
    [Range(1, 240, ErrorMessage = "Уақыт шегі 1–240 минут аралығында болуы керек."), Display(Name = "Уақыт шегі, минут")]
    public int TimeLimitMinutes { get; set; } = 30;
}

public sealed class QuestionInputModel
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Сұрақ мәтінін енгізіңіз."), StringLength(3000, ErrorMessage = "Сұрақ 3000 таңбадан аспауы керек."), Display(Name = "Сұрақ")]
    public string Text { get; set; } = string.Empty;
    [StringLength(3000, ErrorMessage = "Түсіндірме 3000 таңбадан аспауы керек."), Display(Name = "Түсіндірме (нәтижеде көрсетіледі)")]
    public string? Explanation { get; set; }
    [Display(Name = "Сұрақ түрі")]
    public QuestionType Type { get; set; } = QuestionType.SingleChoice;
    [Range(1, 100, ErrorMessage = "Ұпай 1–100 аралығында болуы керек."), Display(Name = "Ұпай")]
    public int Points { get; set; } = 1;
    /// <summary>Бір дұрыс жауапты сұрақ үшін 2–6 нұсқа. TrueFalse үшін нұсқалар серверде автоматты құрылады.</summary>
    public List<string?> Options { get; set; } = ["", "", "", ""];
    [Range(0, 5, ErrorMessage = "Дұрыс нұсқаны таңдаңыз."), Display(Name = "Дұрыс нұсқа")]
    public int CorrectOptionIndex { get; set; }
    /// <summary>TrueFalse сұрағы үшін: тұжырым дұрыс па.</summary>
    [Display(Name = "Тұжырым дұрыс")]
    public bool TrueFalseAnswer { get; set; } = true;
}

public sealed class TestTakeViewModel
{
    public Guid AttemptId { get; set; }
    public int TestId { get; set; }
    public int CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    /// <summary>Сервер уақыты (UTC): таймер клиент сағатына емес, серверге негізделеді.</summary>
    public DateTime ServerNow { get; set; } = DateTime.UtcNow;
    public bool IsExpired { get; set; }
    public int PassingPercentage { get; set; }
    public List<TestQuestionViewModel> Questions { get; set; } = [];
}

public sealed class TestQuestionViewModel
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public int Points { get; set; }
    public QuestionType Type { get; set; }
    public List<TestOptionViewModel> Options { get; set; } = [];
}

public sealed class TestOptionViewModel { public int Id { get; set; } public string Text { get; set; } = string.Empty; }
