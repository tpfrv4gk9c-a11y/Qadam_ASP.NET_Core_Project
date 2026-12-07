using Qadam.Models.AI;
using Qadam.Services.AI.ErrorAnalysis;
using Qadam.Services.AI.Recommendations;
using Qadam.Services.AI.StudyPlans;
using Qadam.Services.AI.Tutor;
using Qadam.Services.AI.Usage;

namespace Qadam.ViewModels.AI;

public sealed record AiHubViewModel(bool HasConsent, bool AiAvailable, string? UnavailableReason, string Provider, string Model, AiQuotaInfo Quota, string ConsentVersion);

public sealed record TutorPageViewModel(IReadOnlyList<ConversationSummary> Conversations, AiConversation? Conversation, bool HasConsent, bool AiAvailable,
    string? UnavailableReason, AiQuotaInfo Quota, bool HasActiveTest, int MaxMessageCharacters)
{
    public static readonly string[] SuggestedQuestions =
    [
        "Python-да for циклі мен while циклінің айырмашылығы неде?",
        "C++ тіліндегі көрсеткіш (pointer) дегеніміз не? Қысқа мысал келтір.",
        "SQL-де JOIN түрлерін мысалмен түсіндір.",
        "JavaScript-те let, const және var айырмашылығы қандай?",
        "Бинарлық іздеу алгоритмі қалай жұмыс істейді?"
    ];

    /// <summary>Соңғы хабарлама жауапсыз студент хабарламасы ма (қайта жіберу батырмасы үшін).</summary>
    public bool CanRetry => Conversation?.Messages.OrderBy(m => m.Id).LastOrDefault() is { Role: AiMessageRole.User, Status: not AiMessageStatus.Completed };
}

public sealed record StudyPlanPageViewModel(IReadOnlyList<(int CourseId, string Title)> Courses, int? SelectedCourseId, StudyPlanView? Plan,
    IReadOnlyList<int> AllowedMinutes, bool HasConsent, bool AiAvailable, string? UnavailableReason);

/// <summary>Student dashboard-тағы AI блогы: тек сақталған деректер (dashboard ашылғанда AI шақырылмайды).</summary>
public sealed record DashboardAiViewModel(IReadOnlyList<RecommendationCard> Recommendations, IReadOnlyList<SystemRecommendation> SystemRecommendations,
    IReadOnlyList<Services.AI.Context.WeakTopic> WeakTopics, (Guid AttemptId, string Test, DateTime At)? LatestAnalysis, StudyPlanView? Plan,
    bool HasConsent, bool AiAvailable, bool HasEnrollments);
