using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Services.Common;
using Qadam.Services.Gamification;
using Qadam.Services.Interfaces;

namespace Qadam.Services.Implementations;

public sealed class TestService(ApplicationDbContext db, IAnalyticsService analytics, IXpLedger? xpLedger = null, IAchievementService? achievementService = null) : ITestService
{
    private readonly IXpLedger _xp = xpLedger ?? XpLedger.CreateDefault(db);
    private readonly IAchievementService _achievements = achievementService ?? AchievementService.CreateDefault(db);

    /// <summary>Желі кідірісі үшін уақыт шегіне қосылатын шағын рұқсат.</summary>
    public static readonly TimeSpan SubmitGracePeriod = TimeSpan.FromSeconds(30);

    public async Task<TestAttempt> StartAsync(int testId, string studentId, CancellationToken cancellationToken = default)
    {
        var test = await db.Tests.AsNoTracking()
            .Include(x => x.Questions).ThenInclude(x => x.Options)
            .SingleOrDefaultAsync(x => x.Id == testId
                                       && x.Status == PublicationStatus.Published
                                       && x.Course.Status == PublicationStatus.Published
                                       && (x.TopicId == null || x.Topic!.Status == PublicationStatus.Published), cancellationToken)
            ?? throw BusinessRule.Violation("Тест табылмады немесе жарияланбаған.");
        if (!await db.Enrollments.AnyAsync(x => x.CourseId == test.CourseId && x.StudentId == studentId, cancellationToken))
            throw new UnauthorizedAccessException("Курсқа тіркелу қажет.");
        if (test.Questions.Count == 0 || test.Questions.Any(q => q.Options.Count < 2 || q.Options.Count(o => o.IsCorrect) != 1))
            throw BusinessRule.Violation("Тест дұрыс конфигурацияланбаған. Оқытушыға хабарласыңыз.");

        // SQLite-та BEGIN IMMEDIATE: тексеру мен қосу арасында басқа сұраныс attempt құра алмайды.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var active = await db.TestAttempts
            .Where(x => x.TestId == testId && x.StudentId == studentId && !x.IsCompleted)
            .OrderByDescending(x => x.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (active is not null && active.ExpiresAt > now && active.QuestionsSnapshotJson != "[]")
        {
            await transaction.CommitAsync(cancellationToken);
            return active;
        }

        var snapshot = test.Questions.OrderBy(q => q.Order).Select(q => new AttemptQuestionSnapshot(
            q.Id, q.Order, q.Text, q.Explanation, q.Type, q.Points,
            q.Options.OrderBy(o => o.Order).Select(o => new AttemptOptionSnapshot(o.Id, o.Order, o.Text, o.IsCorrect)).ToList())).ToList();

        var attempt = new TestAttempt
        {
            TestId = testId,
            StudentId = studentId,
            StartedAt = now,
            TestTitleSnapshot = test.Title,
            PassingPercentageSnapshot = test.PassingPercentage,
            TimeLimitMinutesSnapshot = test.TimeLimitMinutes,
            QuestionsSnapshotJson = AttemptSnapshotSerializer.Serialize(snapshot),
            MaximumPoints = snapshot.Sum(x => x.Points)
        };
        db.TestAttempts.Add(attempt);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return attempt;
    }

    public async Task<TestAttempt> SubmitAsync(Guid attemptId, string studentId, IReadOnlyDictionary<int, int?> answers, CancellationToken cancellationToken = default)
    {
        var current = await db.TestAttempts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.PublicId == attemptId && x.StudentId == studentId, cancellationToken)
            ?? throw BusinessRule.Violation("Тест әрекеті табылмады.");
        if (current.IsCompleted) return await LoadCompletedAsync(current.Id, cancellationToken);
        if (DateTime.UtcNow > current.ExpiresAt + SubmitGracePeriod)
            throw BusinessRule.Violation("Тест уақыты аяқталды. Жауаптар қабылданбайды.");

        var questions = AttemptSnapshotSerializer.Deserialize(current.QuestionsSnapshotJson);
        if (questions.Count == 0) throw BusinessRule.Violation("Бұл тест әрекеті ескі форматта сақталған. Тестті қайта бастаңыз.");
        var questionIds = questions.Select(x => x.QuestionId).ToHashSet();
        if (answers.Keys.Any(x => !questionIds.Contains(x)))
            throw BusinessRule.Violation("Жауап бұл тестке тиесілі емес сұраққа жіберілді.");

        var graded = new List<AttemptAnswer>();
        var earned = 0;
        var maximum = 0;
        foreach (var question in questions.OrderBy(x => x.Order))
        {
            maximum += question.Points;
            answers.TryGetValue(question.QuestionId, out var selectedId);
            var selected = selectedId.HasValue ? question.Options.SingleOrDefault(x => x.OptionId == selectedId.Value) : null;
            if (selectedId.HasValue && selected is null) throw BusinessRule.Violation("Жауап нұсқасы сұраққа тиесілі емес.");
            var correct = question.Options.Single(x => x.IsCorrect);
            var isCorrect = selected?.OptionId == correct.OptionId;
            if (isCorrect) earned += question.Points;
            graded.Add(new AttemptAnswer
            {
                TestAttemptId = current.Id,
                QuestionId = question.QuestionId,
                // Нұсқа кейін өшірілсе де snapshot мәтіні сақталады; FK тек бар нұсқаға қойылады.
                SelectedAnswerOptionId = null,
                QuestionSnapshot = question.Text,
                SelectedAnswerSnapshot = selected?.Text,
                CorrectAnswerSnapshot = correct.Text,
                ExplanationSnapshot = question.Explanation,
                IsCorrect = isCorrect,
                PointsAwarded = isCorrect ? question.Points : 0
            });
            if (selected is not null) graded[^1].SelectedAnswerOptionId = selected.OptionId;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTime.UtcNow;
        // Атомарлы "claim": тек бір сұраныс аяқталмаған attempt-ті completed күйге ауыстыра алады.
        var claimed = await db.TestAttempts
            .Where(x => x.Id == current.Id && !x.IsCompleted)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsCompleted, true).SetProperty(x => x.SubmittedAt, now), cancellationToken);
        if (claimed == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return await LoadCompletedAsync(current.Id, cancellationToken);
        }

        // Жауап нұсқасы snapshot-тан кейін өшірілген болса, FK-ны null қалдырамыз (мәтін snapshot-та бар).
        var optionIds = graded.Where(x => x.SelectedAnswerOptionId.HasValue).Select(x => x.SelectedAnswerOptionId!.Value).ToList();
        var existingOptions = await db.AnswerOptions.Where(x => optionIds.Contains(x.Id)).Select(x => x.Id).ToListAsync(cancellationToken);
        var existingQuestions = await db.Questions.Where(x => questionIds.Contains(x.Id)).Select(x => x.Id).ToListAsync(cancellationToken);
        foreach (var answer in graded)
            if (answer.SelectedAnswerOptionId.HasValue && !existingOptions.Contains(answer.SelectedAnswerOptionId.Value)) answer.SelectedAnswerOptionId = null;
        db.AttemptAnswers.AddRange(graded.Where(x => existingQuestions.Contains(x.QuestionId)));

        var percentage = maximum == 0 ? 0 : Math.Round(earned * 100m / maximum, 2);
        var passed = percentage >= current.PassingPercentageSnapshot;
        await db.TestAttempts.Where(x => x.Id == current.Id).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.EarnedPoints, earned)
            .SetProperty(x => x.MaximumPoints, maximum)
            .SetProperty(x => x.Percentage, percentage)
            .SetProperty(x => x.Passed, passed)
            .SetProperty(x => x.UpdatedAt, now), cancellationToken);
        await analytics.StageAsync(AnalyticsEventKeys.TestCompleted(current.Id), studentId,
            passed ? AnalyticsEventTypes.TestPassed : AnalyticsEventTypes.TestCompleted, "TestAttempt", current.Id.ToString(),
            new { testId = current.TestId, percentage, earned, maximum, passed }, cancellationToken);
        if (passed)
        {
            // XP логикалық тест бойынша (attempt емес): бір тесттен алғаш өту ғана 30 XP береді.
            var courseId = await db.Tests.Where(x => x.Id == current.TestId).Select(x => x.CourseId).SingleAsync(cancellationToken);
            await _xp.StageAwardAsync(XpRuleCodes.TestFirstPass, studentId, current.TestId, courseId, now, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await GamificationHooks.EvaluateQuietlyAsync(_achievements, studentId, cancellationToken);
        return await LoadCompletedAsync(current.Id, cancellationToken);
    }

    private Task<TestAttempt> LoadCompletedAsync(int id, CancellationToken cancellationToken) =>
        db.TestAttempts.AsNoTracking().Include(x => x.Answers).SingleAsync(x => x.Id == id, cancellationToken);
}
