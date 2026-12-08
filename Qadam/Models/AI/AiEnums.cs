using System.ComponentModel.DataAnnotations;

namespace Qadam.Models.AI;

/// <summary>AI сұранысының (талдау/жоспар) өмірлік циклі.</summary>
public enum AiRequestStatus
{
    [Display(Name = "Орындалуда")] Pending = 0,
    [Display(Name = "Дайын")] Completed = 1,
    [Display(Name = "Сәтсіз")] Failed = 2,
    [Display(Name = "Тоқтатылды")] Cancelled = 3,
    [Display(Name = "Ескірген")] Expired = 4
}

/// <summary>Admin AI мониторингіндегі сервис күйі: конфигурация + соңғы нақты provider нәтижесі (жалған «Online» жоқ).</summary>
public enum AiServiceState
{
    [Display(Name = "Өшірулі")] Disabled = 0,
    [Display(Name = "Конфигурацияланбаған")] NotConfigured = 1,
    [Display(Name = "Бапталған, бірақ тексерілмеген")] ConfiguredNotVerified = 2,
    [Display(Name = "Қолжетімді")] Available = 3,
    [Display(Name = "API кілті жарамсыз")] InvalidCredentials = 4,
    [Display(Name = "Лимит шегінде (429)")] RateLimited = 5,
    [Display(Name = "Provider қолжетімсіз")] ProviderUnavailable = 6
}

public enum AiFeature
{
    [Display(Name = "Тест қателерін талдау")] ErrorAnalysis = 1,
    [Display(Name = "Материал ұсыну")] Recommendation = 2,
    [Display(Name = "AI Tutor")] Tutor = 3,
    [Display(Name = "Оқу жоспары")] StudyPlan = 4,
    [Display(Name = "Provider тексерісі")] HealthCheck = 5
}

/// <summary>Provider/валидация қатесінің санаты. Пайдаланушыға тек санат бойынша қазақша хабар көрсетіледі (ішкі мәтін емес).</summary>
public enum AiErrorCategory
{
    [Display(Name = "—")] None = 0,
    [Display(Name = "Конфигурацияланбаған")] NotConfigured = 1,
    [Display(Name = "Жарамсыз сұраныс (400)")] InvalidRequest = 2,
    [Display(Name = "API кілті жарамсыз (401)")] Unauthorized = 3,
    [Display(Name = "Рұқсат жоқ (403)")] Forbidden = 4,
    [Display(Name = "Модель қолжетімсіз (404)")] ModelUnavailable = 5,
    [Display(Name = "Provider лимиті (429)")] RateLimited = 6,
    [Display(Name = "Provider қолжетімсіз (5xx)")] ProviderUnavailable = 7,
    [Display(Name = "Желі қатесі")] Network = 8,
    [Display(Name = "Timeout")] Timeout = 9,
    [Display(Name = "Тоқтатылды")] Cancelled = 10,
    [Display(Name = "Бос жауап")] EmptyResponse = 11,
    [Display(Name = "Жарамсыз JSON")] InvalidJson = 12,
    [Display(Name = "Schema сәйкес емес")] InvalidSchema = 13,
    [Display(Name = "Жауап қысқартылған")] Truncated = 14,
    [Display(Name = "Бизнес-валидация")] ValidationFailed = 15,
    [Display(Name = "Сұраныс тым үлкен (413)")] PayloadTooLarge = 16,
    [Display(Name = "Белгісіз")] Unknown = 17
}

public enum AiUsageStatus
{
    [Display(Name = "Орындалуда")] Pending = 0,
    [Display(Name = "Сәтті")] Succeeded = 1,
    [Display(Name = "Сәтсіз")] Failed = 2,
    [Display(Name = "Кэш")] CacheHit = 3,
    [Display(Name = "Ескірген")] Expired = 4,
    [Display(Name = "Тоқтатылды")] Cancelled = 5
}

public enum RecommendationStatus
{
    [Display(Name = "Белсенді")] Active = 0,
    [Display(Name = "Ашылды")] Opened = 1,
    [Display(Name = "Аяқталды")] Completed = 2,
    [Display(Name = "Жабылды")] Dismissed = 3,
    [Display(Name = "Ескірген")] Expired = 4
}

public enum RecommendationPriority
{
    [Display(Name = "Жоғары")] High = 0,
    [Display(Name = "Орташа")] Medium = 1,
    [Display(Name = "Төмен")] Low = 2
}

public enum RecommendationPurpose
{
    [Display(Name = "Жаңа сабақ")] NewLesson = 0,
    [Display(Name = "Қайталау")] Review = 1
}

public enum AiMessageRole { User = 0, Assistant = 1 }

public enum AiMessageStatus
{
    [Display(Name = "Жіберілді")] Completed = 0,
    [Display(Name = "Жауап алынбады")] Failed = 1,
    [Display(Name = "Тоқтатылды")] Cancelled = 2
}
