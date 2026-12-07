using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Models.Gamification;
using Qadam.Models.Learning;
using Qadam.Options;

namespace Qadam.Services.Gamification;

/// <summary>
/// XP ledger-дің жазу жағы. Әдістер жазбаларды DbContext-ке тек қосады (SaveChanges жасамайды): оларды шақырушы
/// оқу әрекетімен бір транзакцияда сақтайды. Сондықтан оқу әрекеті сақталып, XP сақталмай қалуы мүмкін емес.
/// Қайталанудан қорғаныс: алдын ала тексеру + UNIQUE(EventKey) + UNIQUE(UserId, RuleCode, SourceId).
/// </summary>
public interface IXpLedger
{
    /// <summary>Марапатты қосады. Бұрын берілген болса false. Сома конфигурациядан алынып, жазбаға көшіріледі.</summary>
    Task<bool> StageAwardAsync(string ruleCode, string studentId, int sourceId, int? courseId, DateTime occurredAt, CancellationToken cancellationToken = default);

    /// <summary>
    /// Барлық міндетті жарияланған материалдар аяқталған болса (сақталған деректер бойынша), CourseCompletion және
    /// COURSE_COMPLETED марапатын бір рет қосады. Материалы жоқ курс аяқталған саналмайды.
    /// </summary>
    Task<bool> StageCourseCompletionIfReachedAsync(string studentId, int courseId, DateTime occurredAt, CancellationToken cancellationToken = default);

    int AmountFor(string ruleCode);
}

public sealed class XpLedger(ApplicationDbContext db, IOptions<GamificationOptions> options) : IXpLedger
{
    public static XpLedger CreateDefault(ApplicationDbContext db) => new(db, Microsoft.Extensions.Options.Options.Create(new GamificationOptions()));

    public int AmountFor(string ruleCode)
    {
        var o = options.Value;
        return ruleCode switch
        {
            XpRuleCodes.ResourceCompleted => o.ResourceCompletedXp,
            XpRuleCodes.TestFirstPass => o.TestFirstPassXp,
            XpRuleCodes.AssignmentPassed => o.AssignmentPassedXp,
            XpRuleCodes.CourseCompleted => o.CourseCompletedXp,
            _ => throw new ArgumentOutOfRangeException(nameof(ruleCode), ruleCode, "Белгісіз XP ережесі.")
        };
    }

    public async Task<bool> StageAwardAsync(string ruleCode, string studentId, int sourceId, int? courseId, DateTime occurredAt, CancellationToken cancellationToken = default)
    {
        var key = XpRuleCodes.Key(ruleCode, studentId, sourceId);
        if (db.XpEvents.Local.Any(x => x.EventKey == key)) return false;
        if (await db.XpEvents.AnyAsync(x => x.EventKey == key, cancellationToken)) return false;
        db.XpEvents.Add(new XpEvent
        {
            UserId = studentId,
            EventKey = key,
            RuleCode = ruleCode,
            SourceType = XpRuleCodes.SourceTypeFor(ruleCode),
            SourceId = sourceId.ToString(),
            CourseId = courseId,
            Points = AmountFor(ruleCode),
            OccurredAt = DateTime.SpecifyKind(occurredAt, DateTimeKind.Utc)
        });
        return true;
    }

    public async Task<bool> StageCourseCompletionIfReachedAsync(string studentId, int courseId, DateTime occurredAt, CancellationToken cancellationToken = default)
    {
        if (db.CourseCompletions.Local.Any(x => x.StudentId == studentId && x.CourseId == courseId)) return false;
        if (await db.CourseCompletions.AnyAsync(x => x.StudentId == studentId && x.CourseId == courseId, cancellationToken)) return false;

        // Phase 01 прогресс формуласымен бірдей: тек міндетті, жарияланған материалдар (жарияланған тақырыпта).
        var required = db.Resources.Where(x => x.Topic.CourseId == courseId && x.IsRequired
                                               && x.Status == PublicationStatus.Published
                                               && x.Topic.Status == PublicationStatus.Published);
        var total = await required.CountAsync(cancellationToken);
        if (total == 0) return false;
        var done = await required.CountAsync(x => x.ProgressRecords.Any(p => p.StudentId == studentId), cancellationToken);
        if (done < total) return false;

        db.CourseCompletions.Add(new CourseCompletion
        {
            CourseId = courseId,
            StudentId = studentId,
            CompletedAt = DateTime.SpecifyKind(occurredAt, DateTimeKind.Utc),
            RequiredResourcesAtCompletion = total
        });
        await StageAwardAsync(XpRuleCodes.CourseCompleted, studentId, courseId, courseId, occurredAt, cancellationToken);
        return true;
    }
}
