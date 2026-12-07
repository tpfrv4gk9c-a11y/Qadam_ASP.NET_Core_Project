using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Models.AI;
using Qadam.Models.Common;
using Qadam.Options;
using Qadam.Services.AI.Context;
using Qadam.Services.AI.Prompts;
using Qadam.Services.AI.Providers;
using Qadam.Services.AI.Usage;
using Qadam.Services.AI.Validation;
using Qadam.Services.Common;

namespace Qadam.Services.AI.StudyPlans;

public sealed record PlanResource(int ResourceId, string Title, bool Completed, bool Available);
public sealed record PlanDay(int Day, string Title, string? Goal, int EstimatedMinutes, IReadOnlyList<PlanResource> Resources)
{
    /// <summary>Күн аяқталды: барлық жарамды материал нақты ResourceProgress бойынша аяқталған (материалсыз күн — бақыланбайды).</summary>
    public bool Trackable => Resources.Any(r => r.Available);
    public bool Completed => Trackable && Resources.Where(r => r.Available).All(r => r.Completed);
}
public sealed record StudyPlanView(int Id, int CourseId, string CourseTitle, string Title, string? Summary, int MinutesPerDay, DateTime CreatedAt, string? Model,
    IReadOnlyList<PlanDay> Days)
{
    public int TrackableDays => Days.Count(d => d.Trackable);
    public int CompletedDays => Days.Count(d => d.Completed);
    public int ProgressPercent => TrackableDays == 0 ? 0 : CompletedDays * 100 / TrackableDays;
    public bool IsCompleted => TrackableDays > 0 && CompletedDays == TrackableDays;
}

public interface IAiStudyPlanService
{
    IReadOnlyList<int> AllowedMinutes { get; }
    Task<StudyPlanView?> GetActiveAsync(string studentId, int? courseId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(int CourseId, string Title)>> EnrolledCoursesAsync(string studentId, CancellationToken cancellationToken = default);
    Task<(int? PlanId, string? Error)> CreateAsync(string studentId, int courseId, int minutesPerDay, CancellationToken cancellationToken = default);
}

/// <summary>
/// 7 күндік жоспар: тек тіркелген курстың жарияланған материалдарынан; AI берген id-лер кандидаттармен тексеріледі,
/// күндік уақыт таңдалған шектен аспайды. Прогресс сақталмайды — нақты ResourceProgress-тен есептеледі. XP берілмейді.
/// </summary>
public sealed class AiStudyPlanService(ApplicationDbContext db, AiContextBuilder contexts, AiExecutor executor, IAiUsageService usage,
    IAiConsentService consent, AiAvailability availability) : IAiStudyPlanService
{
    private static readonly StudyPlanPromptV1 Prompt = StudyPlanPromptV1.Instance;
    public IReadOnlyList<int> AllowedMinutes { get; } = [15, 30, 60, 90];

    public async Task<IReadOnlyList<(int CourseId, string Title)>> EnrolledCoursesAsync(string studentId, CancellationToken cancellationToken = default) =>
        (await db.Enrollments.AsNoTracking().Where(x => x.StudentId == studentId && x.Course.Status == PublicationStatus.Published)
            .OrderBy(x => x.Course.Title).Select(x => new { x.CourseId, x.Course.Title }).ToListAsync(cancellationToken))
        .Select(x => (x.CourseId, x.Title)).ToList();

    public async Task<StudyPlanView?> GetActiveAsync(string studentId, int? courseId = null, CancellationToken cancellationToken = default)
    {
        var plan = await db.AiStudyPlans.AsNoTracking().Include(x => x.Items).Include(x => x.Course)
            .Where(x => x.UserId == studentId && x.IsActive && (courseId == null || x.CourseId == courseId))
            .OrderByDescending(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        if (plan is null) return null;
        var ids = plan.Items.SelectMany(i => ParseIds(i.ResourceIds)).Distinct().ToList();
        var resources = await db.Resources.AsNoTracking().Where(x => ids.Contains(x.Id))
            .Select(x => new
            {
                x.Id, x.Title,
                Available = x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published,
                Completed = x.ProgressRecords.Any(p => p.StudentId == studentId)
            }).ToDictionaryAsync(x => x.Id, cancellationToken);
        var days = plan.Items.OrderBy(i => i.Day).Select(i => new PlanDay(i.Day, i.Title, i.Goal, i.EstimatedMinutes,
            ParseIds(i.ResourceIds).Where(resources.ContainsKey).Select(id => new PlanResource(id, resources[id].Title, resources[id].Completed, resources[id].Available)).ToList())).ToList();
        return new StudyPlanView(plan.Id, plan.CourseId, plan.Course.Title, plan.Title, plan.Summary, plan.MinutesPerDay, plan.CreatedAt, plan.Model, days);
    }

    public async Task<(int? PlanId, string? Error)> CreateAsync(string studentId, int courseId, int minutesPerDay, CancellationToken cancellationToken = default)
    {
        if (!AllowedMinutes.Contains(minutesPerDay)) throw BusinessRule.Violation("Күндік уақыт тек 15, 30, 60 немесе 90 минут болуы мүмкін.");
        await consent.EnsureReadyAsync(availability, studentId, cancellationToken);
        var built = await contexts.BuildStudyPlanAsync(studentId, courseId, minutesPerDay, cancellationToken);
        if (built is null) return (null, null); // тіркелмеген/жарияланбаған курс → 404
        var (_, context) = built.Value;
        if (context.Data.Candidates.Count == 0)
            throw BusinessRule.Violation("Бұл курста жоспарлайтын материал жоқ: барлығы аяқталған және әлсіз тақырып табылмады.");

        var reservation = await usage.ReserveAsync(studentId, AiFeature.StudyPlan, cancellationToken);
        var candidateIds = context.Data.Candidates.Select(x => x.ResourceId).ToHashSet();
        AiExecution<StudyPlanOutput> result;
        try
        {
            result = await executor.ExecuteAsync(reservation, AiPromptBuilder.Build(Prompt, AiFeature.StudyPlan, context.Json),
                content => AiResponseValidator.ValidateStudyPlan(AiResponseValidator.Parse<StudyPlanOutput>(content), candidateIds, minutesPerDay), cancellationToken);
        }
        catch (AiProviderException ex)
        {
            return (null, ex.Message);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.AiStudyPlans.Where(x => x.UserId == studentId && x.CourseId == courseId && x.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), cancellationToken);
        var plan = new AiStudyPlan
        {
            UserId = studentId, CourseId = courseId, MinutesPerDay = minutesPerDay, Title = result.Value.Title, Summary = result.Value.Summary,
            Provider = executor.ProviderName, Model = result.Model, PromptVersion = Prompt.Version,
            Items = result.Value.Days.Select(d => new AiStudyPlanItem
            {
                Day = d.Day, Title = d.Title, Goal = d.Goal, EstimatedMinutes = d.EstimatedMinutes, ResourceIds = string.Join(',', d.ResourceIds)
            }).ToList()
        };
        db.AiStudyPlans.Add(plan);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (plan.Id, null);
    }

    internal static IEnumerable<int> ParseIds(string csv) =>
        csv.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var id) ? id : 0).Where(x => x > 0);
}
