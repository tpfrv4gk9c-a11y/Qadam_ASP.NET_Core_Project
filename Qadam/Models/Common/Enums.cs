using System.ComponentModel.DataAnnotations;

namespace Qadam.Models.Common;

public enum PublicationStatus
{
    [Display(Name = "Жоба (draft)")] Draft = 0,
    [Display(Name = "Жарияланған")] Published = 1,
    [Display(Name = "Архив")] Archived = 2
}

public enum CourseDifficulty
{
    [Display(Name = "Бастауыш")] Beginner = 0,
    [Display(Name = "Орта")] Intermediate = 1,
    [Display(Name = "Жоғары")] Advanced = 2
}

public enum ResourceType
{
    [Display(Name = "Мәтіндік сабақ")] TextLesson = 0,
    [Display(Name = "Код мысалы")] CodeExample = 1,
    [Display(Name = "Сыртқы видео")] ExternalVideo = 2,
    [Display(Name = "Құжат сілтемесі")] Document = 3,
    [Display(Name = "Сыртқы сілтеме")] ExternalLink = 4
}

public enum QuestionType
{
    [Display(Name = "Бір дұрыс жауап")] SingleChoice = 0,
    [Display(Name = "Дұрыс / Жалған")] TrueFalse = 1
}

public enum SubmissionStatus
{
    [Display(Name = "Жіберілді")] Submitted = 0,
    [Display(Name = "Тексерілуде")] UnderReview = 1,
    [Display(Name = "Бағаланды")] Graded = 2,
    [Display(Name = "Қайта тапсыру қажет")] RevisionRequired = 3
}

public enum AssignmentStatus
{
    [Display(Name = "Жоба (draft)")] Draft = 0,
    [Display(Name = "Жарияланған")] Published = 1,
    [Display(Name = "Архив")] Archived = 2
}
