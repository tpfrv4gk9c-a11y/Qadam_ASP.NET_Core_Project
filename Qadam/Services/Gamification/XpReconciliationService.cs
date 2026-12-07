using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Models.Gamification;
using Qadam.Models.Learning;
using Qadam.Options;

namespace Qadam.Services.Gamification;

/// <summary>Reconciliation нәтижесі (dry-run немесе нақты қолдану).</summary>
public sealed record ReconciliationReport(
    bool Applied,
    int MissingResourceXp,
    int MissingTestXp,
    int MissingAssignmentXp,
    int MissingCourseCompletions,
    int SkippedCourseCompletionsUnknownTime,
    int StudentsAffected,
    int AchievementsAwarded,
    int XpAdded)
{
    public int TotalMissing => MissingResourceXp + MissingTestXp + MissingAssignmentXp + MissingCourseCompletions;
}

/// <summary>Admin үшін read-only тұтастық ақпараты.</summary>
public sealed record LedgerIntegrityInfo(
    int LedgerEntries,
    int TotalXp,
    IReadOnlyList<(string RuleCode, int Count, int Xp)> ByRule,
    int DuplicateGroups,
    int EntriesWithNonCurrentAmount,
    int CourseCompletions,
    int UnlockedAchievements,
    ReconciliationReport Preview);

public interface IXpReconciliationService
{
    /// <summary>Ештеңе жазбайды: қанша XP/аяқтау жетіспейтінін есептейді.</summary>
    Task<ReconciliationReport> PreviewAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Сақталған жарамды деректерден жетіспейтін XP мен курс аяқтауларын қосады (idempotent: қайта іске қосу 0 қосады).
    /// Бастапқы уақыт белгілері сақталады. Содан кейін әсер еткен студенттердің жетістіктері бағаланады.
    /// </summary>
    Task<ReconciliationReport> ReconcileAsync(CancellationToken cancellationToken = default);

    Task<LedgerIntegrityInfo> GetIntegrityAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// XP backfill / reconciliation. Ережелер:
/// <list type="bullet">
/// <item>Тек сақталған деректер: ResourceProgress, аяқталған TestAttempt (Passed), бағаланған Submission.</item>
/// <item>Уақыт: материал — CompletedAt; тест — бірінші өткен attempt-тің SubmittedAt; тапсырма — шекті өткен ең ерте GradedAt.</item>
/// <item>XP алушы — әрқашан студент (StudentId), бағалаушы оқытушы емес.</item>
/// <item>Курс аяқтау тек уақыты сенімді анықталса қосылады: барлық қазіргі міндетті материалдар аяқталған және
/// курс мазмұны (тақырып/материал) соңғы аяқтаудан кейін өзгертілмеген. Әйтпесе — "уақыты белгісіз" ретінде өткізіледі.</item>
/// </list>
/// </summary>
public sealed class XpReconciliationService(
    ApplicationDbContext db,
    IXpLedger ledger,
    IAchievementService achievements,
    IOptions<GamificationOptions> options,
    ILogger<XpReconciliationService> logger) : IXpReconciliationService
{
    private sealed record Candidate(string RuleCode, string StudentId, int SourceId, int? CourseId, DateTime OccurredAt);
    private sealed record CompletionCandidate(string StudentId, int CourseId, DateTime CompletedAt, int Required);
    private sealed record Plan(List<Candidate> Awards, List<CompletionCandidate> Completions, int SkippedUnknown);

    public async Task<ReconciliationReport> PreviewAsync(CancellationToken cancellationToken = default)
    {
        var plan = await BuildPlanAsync(cancellationToken);
        return ToReport(plan, applied: false, achievementsAwarded: 0, xpAdded: 0);
    }

    public async Task<ReconciliationReport> ReconcileAsync(CancellationToken cancellationToken = default)
    {
        Plan plan;
        var xpAdded = 0;
        // BEGIN IMMEDIATE: қатар жүріп жатқан live марапаттармен сериялық орындалады; жоспар транзакция ішінде қайта құрылады.
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            plan = await BuildPlanAsync(cancellationToken);
            var staged = 0;
            foreach (var completion in plan.Completions)
            {
                db.CourseCompletions.Add(new CourseCompletion
                {
                    CourseId = completion.CourseId,
                    StudentId = completion.StudentId,
                    CompletedAt = DateTime.SpecifyKind(completion.CompletedAt, DateTimeKind.Utc),
                    RequiredResourcesAtCompletion = completion.Required
                });
                if (await ledger.StageAwardAsync(XpRuleCodes.CourseCompleted, completion.StudentId, completion.CourseId, completion.CourseId, completion.CompletedAt, cancellationToken))
                    xpAdded += ledger.AmountFor(XpRuleCodes.CourseCompleted);
                if (++staged % 500 == 0) await db.SaveChangesAsync(cancellationToken);
            }
            foreach (var award in plan.Awards)
            {
                if (await ledger.StageAwardAsync(award.RuleCode, award.StudentId, award.SourceId, award.CourseId, award.OccurredAt, cancellationToken))
                    xpAdded += ledger.AmountFor(award.RuleCode);
                if (++staged % 500 == 0) await db.SaveChangesAsync(cancellationToken);
            }
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        db.ChangeTracker.Clear();

        // Жетістіктер — туынды күй: барлық белсенділігі бар студент үшін қайта бағаланады (idempotent).
        var students = await StudentsWithLearningDataAsync(cancellationToken);
        var unlocked = 0;
        foreach (var studentId in students)
            unlocked += (await achievements.EvaluateAsync(studentId, cancellationToken)).Count;

        var report = ToReport(plan, applied: true, unlocked, xpAdded);
        logger.LogInformation("XP reconciliation: +{Xp} XP, {Missing} жазба, {Completions} курс аяқтау, {Skipped} өткізілді, {Achievements} жетістік.",
            xpAdded, report.TotalMissing, report.MissingCourseCompletions, report.SkippedCourseCompletionsUnknownTime, unlocked);
        return report;
    }

    public async Task<LedgerIntegrityInfo> GetIntegrityAsync(CancellationToken cancellationToken = default)
    {
        var byRule = await db.XpEvents.AsNoTracking()
            .GroupBy(x => x.RuleCode)
            .Select(g => new { g.Key, Count = g.Count(), Xp = g.Sum(x => x.Points) })
            .ToListAsync(cancellationToken);
        var duplicates = await db.XpEvents.AsNoTracking()
            .GroupBy(x => new { x.UserId, x.RuleCode, x.SourceId })
            .CountAsync(g => g.Count() > 1, cancellationToken);
        var nonCurrent = 0;
        foreach (var rule in XpRuleCodes.All)
        {
            var amount = ledger.AmountFor(rule);
            nonCurrent += await db.XpEvents.CountAsync(x => x.RuleCode == rule && x.Points != amount, cancellationToken);
        }
        return new LedgerIntegrityInfo(
            byRule.Sum(x => x.Count),
            byRule.Sum(x => x.Xp),
            byRule.OrderBy(x => x.Key).Select(x => (x.Key, x.Count, x.Xp)).ToList(),
            duplicates,
            nonCurrent,
            await db.CourseCompletions.CountAsync(cancellationToken),
            await db.UserAchievements.CountAsync(cancellationToken),
            await PreviewAsync(cancellationToken));
    }

    private static ReconciliationReport ToReport(Plan plan, bool applied, int achievementsAwarded, int xpAdded) => new(
        applied,
        plan.Awards.Count(x => x.RuleCode == XpRuleCodes.ResourceCompleted),
        plan.Awards.Count(x => x.RuleCode == XpRuleCodes.TestFirstPass),
        plan.Awards.Count(x => x.RuleCode == XpRuleCodes.AssignmentPassed),
        plan.Completions.Count,
        plan.SkippedUnknown,
        plan.Awards.Select(x => x.StudentId).Concat(plan.Completions.Select(x => x.StudentId)).Distinct().Count(),
        achievementsAwarded,
        xpAdded);

    private async Task<List<string>> StudentsWithLearningDataAsync(CancellationToken cancellationToken)
    {
        var a = await db.ResourceProgress.Select(x => x.StudentId).Distinct().ToListAsync(cancellationToken);
        var b = await db.TestAttempts.Where(x => x.IsCompleted).Select(x => x.StudentId).Distinct().ToListAsync(cancellationToken);
        var c = await db.Submissions.Select(x => x.StudentId).Distinct().ToListAsync(cancellationToken);
        var d = await db.XpEvents.Select(x => x.UserId).Distinct().ToListAsync(cancellationToken);
        return a.Concat(b).Concat(c).Concat(d).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    private async Task<Plan> BuildPlanAsync(CancellationToken cancellationToken)
    {
        var existingKeys = (await db.XpEvents.AsNoTracking().Select(x => x.EventKey).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        var awards = new List<Candidate>();
        void Consider(Candidate c)
        {
            if (existingKeys.Add(XpRuleCodes.Key(c.RuleCode, c.StudentId, c.SourceId))) awards.Add(c);
        }

        // 1) Материал аяқтау: әр (студент, материал) үшін бір прогресс жазбасы (UNIQUE), уақыт — CompletedAt.
        var progress = await db.ResourceProgress.AsNoTracking()
            .Select(x => new { x.StudentId, x.ResourceId, x.Resource.Topic.CourseId, x.CompletedAt })
            .ToListAsync(cancellationToken);
        foreach (var p in progress.OrderBy(x => x.CompletedAt))
            Consider(new Candidate(XpRuleCodes.ResourceCompleted, p.StudentId, p.ResourceId, p.CourseId, p.CompletedAt));

        // 2) Тест: логикалық тест бойынша бірінші өткен аяқталған attempt (Passed attempt-те snapshot бойынша есептелген).
        var passed = await db.TestAttempts.AsNoTracking()
            .Where(x => x.IsCompleted && x.Passed && x.SubmittedAt != null)
            .Select(x => new { x.StudentId, x.TestId, x.Test.CourseId, SubmittedAt = x.SubmittedAt!.Value })
            .ToListAsync(cancellationToken);
        foreach (var t in passed.GroupBy(x => new { x.StudentId, x.TestId }).Select(g => g.OrderBy(x => x.SubmittedAt).First()))
            Consider(new Candidate(XpRuleCodes.TestFirstPass, t.StudentId, t.TestId, t.CourseId, t.SubmittedAt));

        // 3) Тапсырма: шекті (әдепкі 60%) өткен бағаланған submission-дардың ең ерте GradedAt уақыты. Алушы — StudentId.
        var threshold = options.Value.AssignmentPassThresholdPercent;
        var graded = await db.Submissions.AsNoTracking()
            .Where(x => x.Score != null && x.GradedAt != null && x.Status == SubmissionStatus.Graded)
            .Select(x => new { x.StudentId, x.AssignmentId, x.Assignment.CourseId, Score = x.Score!.Value, x.Assignment.MaxScore, GradedAt = x.GradedAt!.Value })
            .ToListAsync(cancellationToken);
        foreach (var s in graded.Where(x => x.Score * 100 >= threshold * x.MaxScore)
                     .GroupBy(x => new { x.StudentId, x.AssignmentId }).Select(g => g.OrderBy(x => x.GradedAt).First()))
            Consider(new Candidate(XpRuleCodes.AssignmentPassed, s.StudentId, s.AssignmentId, s.CourseId, s.GradedAt));

        // 4) Курс аяқтау: тек уақыты сенімді анықталатын жағдайда.
        var completions = new List<CompletionCandidate>();
        var skipped = 0;
        var existingCompletions = (await db.CourseCompletions.AsNoTracking().Select(x => new { x.StudentId, x.CourseId }).ToListAsync(cancellationToken))
            .Select(x => (x.StudentId, x.CourseId)).ToHashSet();
        var required = await db.Resources.AsNoTracking()
            .Where(x => x.IsRequired && x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published)
            .Select(x => new { x.Id, x.Topic.CourseId })
            .ToListAsync(cancellationToken);
        var requiredByCourse = required.GroupBy(x => x.CourseId).ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToHashSet());
        // Курс мазмұнының соңғы өзгерген уақыты (материал/тақырып құру немесе өзгерту).
        var resourceChanges = await db.Resources.AsNoTracking()
            .Select(x => new { x.Topic.CourseId, x.CreatedAt, x.UpdatedAt }).ToListAsync(cancellationToken);
        var topicChanges = await db.Topics.AsNoTracking()
            .Select(x => new { x.CourseId, x.CreatedAt, x.UpdatedAt }).ToListAsync(cancellationToken);
        var lastContentChange = resourceChanges.Select(x => (x.CourseId, At: x.UpdatedAt ?? x.CreatedAt))
            .Concat(topicChanges.Select(x => (x.CourseId, At: x.UpdatedAt ?? x.CreatedAt)))
            .GroupBy(x => x.CourseId).ToDictionary(g => g.Key, g => g.Max(x => x.At));

        foreach (var group in progress.GroupBy(x => new { x.StudentId, x.CourseId }))
        {
            if (existingCompletions.Contains((group.Key.StudentId, group.Key.CourseId))) continue;
            if (!requiredByCourse.TryGetValue(group.Key.CourseId, out var requiredIds) || requiredIds.Count == 0) continue;
            var done = group.Where(x => requiredIds.Contains(x.ResourceId)).ToList();
            if (done.Count < requiredIds.Count) continue;
            var completedAt = done.Max(x => x.CompletedAt);
            if (lastContentChange.TryGetValue(group.Key.CourseId, out var changedAt) && changedAt > completedAt)
            {
                skipped++; // нақты аяқтау уақыты белгісіз — ойдан шығарылмайды
                continue;
            }
            completions.Add(new CompletionCandidate(group.Key.StudentId, group.Key.CourseId, completedAt, requiredIds.Count));
            existingKeys.Add(XpRuleCodes.Key(XpRuleCodes.CourseCompleted, group.Key.StudentId, group.Key.CourseId));
        }

        return new Plan(awards, completions, skipped);
    }
}
