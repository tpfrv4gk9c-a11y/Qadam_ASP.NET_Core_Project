using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.Models.Identity;

public sealed class UserProfile : BaseEntity
{
    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    [MaxLength(500)]
    public string? Biography { get; set; }

    [MaxLength(260)]
    public string? AvatarPath { get; set; }

    /// <summary>Рейтингке қатысу (әдепкі бойынша өшірулі — private-by-default).</summary>
    public bool LeaderboardOptIn { get; set; }

    /// <summary>Рейтингте көрсетілетін атау; бос болса аты мен тегінің бас әрпі қолданылады.</summary>
    [MaxLength(60)]
    public string? LeaderboardAlias { get; set; }

    /// <summary>
    /// Студент "жаңа деңгей" хабарламасын көрген соңғы деңгей (тек UI күйі). Level өзі сақталмайды — XP-ден есептеледі.
    /// </summary>
    public int AcknowledgedLevel { get; set; } = 1;

    /// <summary>AI функцияларына келісім уақыты (null — келісім жоқ). Келісімсіз AI provider-ге ешқандай дерек жіберілмейді.</summary>
    public DateTime? AiConsentAt { get; set; }

    /// <summary>Келісім берілген privacy notice нұсқасы.</summary>
    [MaxLength(20)]
    public string? AiConsentVersion { get; set; }
}
