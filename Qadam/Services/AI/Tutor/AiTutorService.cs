using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.AI;
using Qadam.Options;
using Qadam.Services.AI.Context;
using Qadam.Services.AI.Prompts;
using Qadam.Services.AI.Providers;
using Qadam.Services.AI.Usage;
using Qadam.Services.AI.Validation;
using Qadam.Services.Common;
using Qadam.Services.Gamification;
using Qadam.Services.Implementations;

namespace Qadam.Services.AI.Tutor;

public sealed record ConversationSummary(int Id, string Title, DateTime LastMessageAt, int Messages);

public sealed record TutorResult(int ConversationId, bool Answered, string? Error);

public interface IAiTutorService
{
    Task<IReadOnlyList<ConversationSummary>> ListAsync(string studentId, CancellationToken cancellationToken = default);
    /// <summary>Тек иесінің сұхбаты (хабарламаларымен); бөтен немесе жоқ болса null.</summary>
    Task<AiConversation?> GetAsync(string studentId, int conversationId, CancellationToken cancellationToken = default);
    Task<int> CreateAsync(string studentId, CancellationToken cancellationToken = default);
    Task<TutorResult?> SendAsync(string studentId, int? conversationId, string message, CancellationToken cancellationToken = default);
    Task<TutorResult?> RetryAsync(string studentId, int conversationId, CancellationToken cancellationToken = default);
    Task<bool> RenameAsync(string studentId, int conversationId, string title, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string studentId, int conversationId, CancellationToken cancellationToken = default);
    Task<bool> HasActiveTestAsync(string studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// AI Tutor. Қауіпсіздік:
/// - әр сұраныс иелік бойынша сүзіледі (бөтен сұхбат → null/404);
/// - рөлді тек сервер қояды; system prompt тарих арқылы өзгертілмейді (тарихта тек user/assistant);
/// - provider-ге соңғы N хабарлама және таңба бюджеті ғана;
/// - белсенді тест кезінде Tutor жабық (тест жауаптары AI-ға жіберілмейді);
/// - AI жауабы Razor арқылы encode етіледі; код серверде орындалмайды; AI-да құрал/DB/файл рұқсаты жоқ.
/// </summary>
public sealed class AiTutorService(ApplicationDbContext db, AiContextBuilder contexts, AiExecutor executor, IAiUsageService usage,
    IAiConsentService consent, AiAvailability availability, IOptions<AiOptions> options, LearningClock clock) : IAiTutorService
{
    private static readonly TutorPromptV1 Prompt = TutorPromptV1.Instance;
    private AiOptions O => options.Value;

    public async Task<IReadOnlyList<ConversationSummary>> ListAsync(string studentId, CancellationToken cancellationToken = default) =>
        await db.AiConversations.AsNoTracking().Where(x => x.UserId == studentId).OrderByDescending(x => x.LastMessageAt)
            .Select(x => new ConversationSummary(x.Id, x.Title, x.LastMessageAt, x.Messages.Count)).Take(O.TutorMaxConversations).ToListAsync(cancellationToken);

    public Task<AiConversation?> GetAsync(string studentId, int conversationId, CancellationToken cancellationToken = default) =>
        db.AiConversations.AsNoTracking().Include(x => x.Messages.OrderBy(m => m.Id))
            .SingleOrDefaultAsync(x => x.Id == conversationId && x.UserId == studentId, cancellationToken);

    public async Task<int> CreateAsync(string studentId, CancellationToken cancellationToken = default)
    {
        if (await db.AiConversations.CountAsync(x => x.UserId == studentId, cancellationToken) >= O.TutorMaxConversations)
            throw BusinessRule.Violation($"Сұхбаттар саны шегіне ({O.TutorMaxConversations}) жетті. Ескі сұхбаттарды өшіріңіз.");
        var conversation = new AiConversation { UserId = studentId, Title = "Жаңа сұхбат", LastMessageAt = clock.UtcNow };
        db.AiConversations.Add(conversation);
        await db.SaveChangesAsync(cancellationToken);
        return conversation.Id;
    }

    public async Task<bool> HasActiveTestAsync(string studentId, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var open = await db.TestAttempts.AsNoTracking().Where(x => x.StudentId == studentId && !x.IsCompleted)
            .Select(x => new { x.StartedAt, x.TimeLimitMinutesSnapshot }).ToListAsync(cancellationToken);
        return open.Any(x => now <= x.StartedAt.AddMinutes(x.TimeLimitMinutesSnapshot) + TestService.SubmitGracePeriod);
    }

    public async Task<TutorResult?> SendAsync(string studentId, int? conversationId, string message, CancellationToken cancellationToken = default)
    {
        var text = (message ?? string.Empty).Trim();
        if (text.Length == 0) throw BusinessRule.Violation("Хабарлама бос.");
        if (text.Length > O.TutorMaxMessageCharacters) throw BusinessRule.Violation($"Хабарлама тым ұзын (ең көбі {O.TutorMaxMessageCharacters} таңба).");
        await consent.EnsureReadyAsync(availability, studentId, cancellationToken);
        if (await HasActiveTestAsync(studentId, cancellationToken))
            throw BusinessRule.Violation("Белсенді тест аяқталғанша AI Tutor уақытша жабық.");

        AiConversation? conversation;
        if (conversationId is { } id)
        {
            conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == id && x.UserId == studentId, cancellationToken);
            if (conversation is null) return null;
        }
        else conversation = null;

        // Квота алдымен: лимит таусылса хабарлама сақталмайды.
        var reservation = await usage.ReserveAsync(studentId, AiFeature.Tutor, cancellationToken);
        if (conversation is null)
        {
            if (await db.AiConversations.CountAsync(x => x.UserId == studentId, cancellationToken) >= O.TutorMaxConversations)
            {
                await usage.FailAsync(reservation, AiErrorCategory.ValidationFailed, 0, 0, cancellationToken: CancellationToken.None);
                throw BusinessRule.Violation($"Сұхбаттар саны шегіне ({O.TutorMaxConversations}) жетті. Ескі сұхбаттарды өшіріңіз.");
            }
            conversation = new AiConversation { UserId = studentId, Title = TitleFrom(text), LastMessageAt = clock.UtcNow };
            db.AiConversations.Add(conversation);
        }
        else if (conversation.Title == "Жаңа сұхбат" && !await db.AiMessages.AnyAsync(x => x.ConversationId == conversation.Id, cancellationToken))
            conversation.Title = TitleFrom(text);

        var userMessage = new AiMessage { Conversation = conversation, Role = AiMessageRole.User, Content = text, Status = AiMessageStatus.Completed };
        db.AiMessages.Add(userMessage);
        conversation.LastMessageAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await AnswerAsync(studentId, conversation, userMessage, reservation, cancellationToken);
    }

    public async Task<TutorResult?> RetryAsync(string studentId, int conversationId, CancellationToken cancellationToken = default)
    {
        var conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == conversationId && x.UserId == studentId, cancellationToken);
        if (conversation is null) return null;
        var last = await db.AiMessages.Where(x => x.ConversationId == conversationId).OrderByDescending(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        if (last is null || last.Role != AiMessageRole.User || last.Status == AiMessageStatus.Completed && await HasAnswerAsync(last, cancellationToken))
            throw BusinessRule.Violation("Қайта жіберетін жауапсыз хабарлама жоқ.");
        await consent.EnsureReadyAsync(availability, studentId, cancellationToken);
        if (await HasActiveTestAsync(studentId, cancellationToken))
            throw BusinessRule.Violation("Белсенді тест аяқталғанша AI Tutor уақытша жабық.");
        var reservation = await usage.ReserveAsync(studentId, AiFeature.Tutor, cancellationToken);
        last.Status = AiMessageStatus.Completed;
        await db.SaveChangesAsync(cancellationToken);
        return await AnswerAsync(studentId, conversation, last, reservation, cancellationToken);
    }

    private Task<bool> HasAnswerAsync(AiMessage message, CancellationToken cancellationToken) =>
        db.AiMessages.AnyAsync(x => x.ConversationId == message.ConversationId && x.Id > message.Id && x.Role == AiMessageRole.Assistant, cancellationToken);

    private async Task<TutorResult> AnswerAsync(string studentId, AiConversation conversation, AiMessage userMessage, int reservation, CancellationToken cancellationToken)
    {
        var request = await BuildRequestAsync(studentId, conversation.Id, cancellationToken);
        try
        {
            var result = await executor.ExecuteAsync(reservation, request, content =>
            {
                var answer = content.Trim();
                if (answer.Length == 0) throw new AiValidationException(AiErrorCategory.EmptyResponse, "бос жауап");
                return new Validated<string>(answer.Length <= 7900 ? answer : answer[..7900] + "\n\n…(жауап қысқартылды)", 0);
            }, cancellationToken);
            db.AiMessages.Add(new AiMessage
            {
                ConversationId = conversation.Id, Role = AiMessageRole.Assistant, Content = result.Value, Model = result.Model,
                InputTokens = result.Usage.InputTokens, OutputTokens = result.Usage.OutputTokens, Status = AiMessageStatus.Completed
            });
            conversation.LastMessageAt = clock.UtcNow;
            await db.SaveChangesAsync(CancellationToken.None);
            return new TutorResult(conversation.Id, true, null);
        }
        catch (AiProviderException ex)
        {
            // Тарих жоғалмайды: студенттің хабарламасы қалады, «Қайта жіберу» мүмкін.
            await db.AiMessages.Where(x => x.Id == userMessage.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status,
                ex.Category == AiErrorCategory.Cancelled ? AiMessageStatus.Cancelled : AiMessageStatus.Failed), CancellationToken.None);
            return new TutorResult(conversation.Id, false, ex.Message);
        }
    }

    /// <summary>Соңғы N сәтті хабарлама + таңба бюджеті. Рөлдер DB-дан (сервер қойған), клиенттен емес.</summary>
    internal async Task<AiRequest> BuildRequestAsync(string studentId, int conversationId, CancellationToken cancellationToken)
    {
        var recent = await db.AiMessages.AsNoTracking().Where(x => x.ConversationId == conversationId && x.Conversation.UserId == studentId
                                                                   && x.Status == AiMessageStatus.Completed)
            .OrderByDescending(x => x.Id).Take(O.TutorHistoryMessages).ToListAsync(cancellationToken);
        var budget = O.MaxInputCharacters;
        var history = new List<AiChatMessage>();
        foreach (var m in recent)
        {
            if (budget - m.Content.Length < 0 && history.Count > 0) break;
            budget -= m.Content.Length;
            history.Insert(0, m.Role == AiMessageRole.Assistant ? AiChatMessage.Assistant(m.Content) : AiChatMessage.User(m.Content));
        }
        // Тарих assistant-тен басталмауы керек.
        while (history.Count > 0 && history[0].Role == "assistant") history.RemoveAt(0);
        var context = await contexts.BuildTutorContextAsync(studentId, cancellationToken);
        return new AiRequest(AiFeature.Tutor, Prompt.SystemPrompt,
            [AiChatMessage.User(AiPromptBuilder.DataMessage(context) + "\n(Student's courses for context. The conversation follows.)"),
             AiChatMessage.Assistant("Түсіндім."), .. history]);
    }

    public async Task<bool> RenameAsync(string studentId, int conversationId, string title, CancellationToken cancellationToken = default)
    {
        var clean = (title ?? string.Empty).Trim();
        if (clean.Length is 0 or > 120) throw BusinessRule.Violation("Атау 1–120 таңба болуы керек.");
        return await db.AiConversations.Where(x => x.Id == conversationId && x.UserId == studentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Title, clean), cancellationToken) > 0;
    }

    /// <summary>Физикалық жою (хабарламалар cascade). Usage журналында мазмұн жоқ, сондықтан агрегат статистика сақталады.</summary>
    public async Task<bool> DeleteAsync(string studentId, int conversationId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await db.AiConversations.AnyAsync(x => x.Id == conversationId && x.UserId == studentId, cancellationToken)) return false;
        await db.AiMessages.Where(x => x.ConversationId == conversationId).ExecuteDeleteAsync(cancellationToken);
        await db.AiConversations.Where(x => x.Id == conversationId && x.UserId == studentId).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static string TitleFrom(string text)
    {
        var line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "Сұхбат";
        return line.Length <= 60 ? line : line[..60] + "…";
    }
}
