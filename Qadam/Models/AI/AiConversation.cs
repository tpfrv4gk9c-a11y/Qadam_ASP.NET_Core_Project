using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.AI;

/// <summary>AI Tutor сұхбаты. Тек иесі (UserId) көреді; жою — хабарламалармен бірге физикалық (privacy).</summary>
public sealed class AiConversation : BaseEntity
{
    [Required] public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    [Required, MaxLength(120)] public string Title { get; set; } = "Жаңа сұхбат";
    /// <summary>Active — жалғыз күй; жою физикалық орындалады (сұхбатты өшіру хабарламаларды да толық жояды).</summary>
    [Required, MaxLength(20)] public string Status { get; set; } = "Active";
    public DateTime LastMessageAt { get; set; } = DateTime.UtcNow;
    public ICollection<AiMessage> Messages { get; set; } = [];
}

public sealed class AiMessage : BaseEntity
{
    public int ConversationId { get; set; }
    public AiConversation Conversation { get; set; } = null!;
    /// <summary>Рөлді тек сервер қояды (клиент мәні қабылданбайды).</summary>
    public AiMessageRole Role { get; set; }
    [Required, MaxLength(8000)] public string Content { get; set; } = string.Empty;
    [MaxLength(120)] public string? Model { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public AiMessageStatus Status { get; set; }
}
