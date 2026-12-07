using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Options;
using Qadam.Services.Common;
using Qadam.Services.Gamification;
using Qadam.Services.Interfaces;

namespace Qadam.Services.Implementations;

public sealed class AssignmentService(ApplicationDbContext db, IAnalyticsService analytics, IXpLedger? xpLedger = null, IAchievementService? achievementService = null, IOptions<GamificationOptions>? gamificationOptions = null) : IAssignmentService
{
    private readonly IXpLedger _xp = xpLedger ?? XpLedger.CreateDefault(db);
    private readonly IAchievementService _achievements = achievementService ?? AchievementService.CreateDefault(db);
    private readonly int _passThreshold = (gamificationOptions?.Value ?? new GamificationOptions()).AssignmentPassThresholdPercent;

    public async Task<Submission> SubmitAsync(int assignmentId, string studentId, string? text, string? code, string? repositoryUrl, CancellationToken cancellationToken = default)
    {
        text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        code = string.IsNullOrWhiteSpace(code) ? null : code.TrimEnd();
        repositoryUrl = string.IsNullOrWhiteSpace(repositoryUrl) ? null : repositoryUrl.Trim();
        if (text is null && code is null && repositoryUrl is null)
            throw BusinessRule.Violation("Кемінде бір жауап түрін толтырыңыз.");
        if (repositoryUrl is not null && !UrlSafety.IsSafeHttpUrl(repositoryUrl))
            throw BusinessRule.Violation("Repository URL тек http/https форматында болуы керек.");

        var assignment = await db.Assignments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == assignmentId && x.Status == AssignmentStatus.Published
                                       && x.Course.Status == PublicationStatus.Published, cancellationToken)
            ?? throw BusinessRule.Violation("Тапсырма табылмады.");
        if (!await db.Enrollments.AnyAsync(x => x.CourseId == assignment.CourseId && x.StudentId == studentId, cancellationToken))
            throw new UnauthorizedAccessException("Курсқа тіркелу қажет.");

        var previous = await db.Submissions.AsNoTracking()
            .Where(x => x.AssignmentId == assignmentId && x.StudentId == studentId)
            .OrderByDescending(x => x.Revision).FirstOrDefaultAsync(cancellationToken);
        if (previous is not null && previous.Status != SubmissionStatus.RevisionRequired)
            throw BusinessRule.Violation("Тапсырма бұрын жіберілген. Оқытушы қайта тапсыруды сұраған жағдайда ғана жаңа нұсқа жіберуге болады.");
        // Deadline тек алғашқы тапсыруға қолданылады; оқытушы қайта тапсыруды сұраса, мерзімнен кейін де жіберуге болады.
        if (previous is null && assignment.DueDate.HasValue && DateTime.UtcNow > assignment.DueDate.Value)
            throw BusinessRule.Violation("Тапсыру мерзімі өтіп кетті.");

        var revision = (previous?.Revision ?? 0) + 1;
        var submission = new Submission
        {
            AssignmentId = assignmentId, StudentId = studentId, TextAnswer = text, CodeAnswer = code,
            RepositoryUrl = repositoryUrl, Revision = revision, Status = SubmissionStatus.Submitted, SubmittedAt = DateTime.UtcNow
        };
        db.Submissions.Add(submission);
        await analytics.StageAsync(AnalyticsEventKeys.AssignmentSubmitted(assignmentId, studentId, revision), studentId,
            AnalyticsEventTypes.AssignmentSubmitted, "Assignment", assignmentId.ToString(), new { revision }, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Unique (AssignmentId, StudentId, Revision): параллель екінші жіберу.
            db.ChangeTracker.Clear();
            throw BusinessRule.Violation("Тапсырма бұрын жіберілген.");
        }
        // Тапсырманы жай жіберу XP бермейді, бірақ streak/жетістік көрсеткіштері жаңаруы мүмкін.
        await GamificationHooks.EvaluateQuietlyAsync(_achievements, studentId, cancellationToken);
        return submission;
    }

    public async Task<Submission> GradeAsync(int submissionId, string teacherId, int score, string? feedback, bool revisionRequired, CancellationToken cancellationToken = default)
    {
        // BEGIN IMMEDIATE: параллель бағалау сұраныстары реттеледі, XP тексеру мен жазу арасында жарыс болмайды.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var submission = await db.Submissions.Include(x => x.Assignment).ThenInclude(x => x.Course)
            .SingleOrDefaultAsync(x => x.Id == submissionId, cancellationToken) ?? throw BusinessRule.Violation("Жауап табылмады.");
        if (submission.Assignment.Course.TeacherId != teacherId) throw new UnauthorizedAccessException("Бұл тапсырманы бағалауға рұқсат жоқ.");
        if (score < 0 || score > submission.Assignment.MaxScore) throw BusinessRule.Violation($"Баға 0–{submission.Assignment.MaxScore} аралығында болуы керек.");
        var hasNewer = await db.Submissions.AnyAsync(x => x.AssignmentId == submission.AssignmentId && x.StudentId == submission.StudentId && x.Revision > submission.Revision, cancellationToken);
        if (hasNewer) throw BusinessRule.Violation("Студент жаңа нұсқа жіберген. Соңғы нұсқаны бағалаңыз.");

        submission.Score = score;
        submission.Feedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
        submission.GradedById = teacherId;
        var gradedAt = DateTime.UtcNow;
        submission.GradedAt = gradedAt;
        submission.Status = revisionRequired ? SubmissionStatus.RevisionRequired : SubmissionStatus.Graded;
        // Бірінші бағалау ғана analytics оқиғасын жазады; қайта бағалау оқиғаны қайталамайды.
        await analytics.StageAsync(AnalyticsEventKeys.AssignmentGraded(submission.Id), submission.StudentId, AnalyticsEventTypes.AssignmentGraded,
            "Submission", submission.Id.ToString(), new { assignmentId = submission.AssignmentId, score, maxScore = submission.Assignment.MaxScore, revisionRequired }, cancellationToken);
        // XP студентке беріледі (бағалаушы оқытушыға емес). Тапсырма бойынша бір рет: алғаш рет қорытынды баға (Graded,
        // "қайта тапсыру қажет" емес) ≥ шекті пайыз болғанда. Кейінгі қайта бағалау берілген XP-ді алмайды және қайталамайды.
        if (!revisionRequired && score * 100 >= _passThreshold * submission.Assignment.MaxScore)
            await _xp.StageAwardAsync(XpRuleCodes.AssignmentPassed, submission.StudentId, submission.AssignmentId, submission.Assignment.CourseId, gradedAt, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await GamificationHooks.EvaluateQuietlyAsync(_achievements, submission.StudentId, cancellationToken);
        return submission;
    }
}
