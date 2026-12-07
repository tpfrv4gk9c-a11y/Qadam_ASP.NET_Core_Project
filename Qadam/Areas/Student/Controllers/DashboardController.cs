using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Models.AI;
using Qadam.Services.AI;
using Qadam.Services.AI.Recommendations;
using Qadam.Services.AI.StudyPlans;
using Qadam.Services.AI.Usage;
using Qadam.Services.Gamification;
using Qadam.ViewModels.AI;
using Qadam.Services.Interfaces;
using Qadam.ViewModels.Student;

namespace Qadam.Areas.Student.Controllers;

/// <summary>Барлық көрсеткіштер тек ағымдағы студенттің деректерінен (StudentId == userId) есептеледі.</summary>
[Area("Student"), Authorize(Roles = "Student")]
public sealed class DashboardController(ApplicationDbContext db, IProgressService progress, IGamificationService gamification, IXpLedger xp,
    IAiRecommendationService recommendations, IAiStudyPlanService plans, AiAvailability availability) : Controller
{
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var enrollments = await db.Enrollments.AsNoTracking()
            .Where(x => x.StudentId == userId && x.Course.Status == PublicationStatus.Published)
            .OrderByDescending(x => x.EnrolledAt)
            .Select(x => new { x.CourseId, x.Course.Title, x.Course.Slug, x.EnrolledAt })
            .ToListAsync();
        var progressMap = await progress.GetCoursesProgressAsync(enrollments.Select(x => x.CourseId).ToList(), userId);
        var courseIds = enrollments.Select(x => x.CourseId).ToList();

        var submittedAssignmentIds = db.Submissions.Where(s => s.StudentId == userId).Select(s => s.AssignmentId);
        var pending = await db.Assignments.AsNoTracking()
            .Where(x => courseIds.Contains(x.CourseId) && x.Status == AssignmentStatus.Published && !submittedAssignmentIds.Contains(x.Id))
            .OrderBy(x => x.DueDate == null).ThenBy(x => x.DueDate)
            .Select(x => new PendingAssignment(x.Id, x.Title, x.Course.Title, x.DueDate))
            .Take(6).ToListAsync();

        var completedAttempts = db.TestAttempts.Where(x => x.StudentId == userId && x.IsCompleted);
        var completedCourseIds = (await db.CourseCompletions.AsNoTracking().Where(x => x.StudentId == userId).Select(x => x.CourseId).ToListAsync()).ToHashSet();
        // AI блогы: тек сақталған ұсыныстар/талдаулар және детерминистік әлсіз тақырыптар (provider шақырылмайды).
        var recPage = await recommendations.GetPageAsync(userId);
        var latest = await db.AiAnalyses.AsNoTracking().Where(x => x.UserId == userId && x.Status == AiRequestStatus.Completed && x.TestAttempt != null)
            .OrderByDescending(x => x.CompletedAt).Select(x => new { x.TestAttempt!.PublicId, x.TestAttempt.TestTitleSnapshot, x.CompletedAt }).FirstOrDefaultAsync();
        return View(new StudentDashboardViewModel
        {
            Ai = new DashboardAiViewModel(recPage.Active.Take(3).ToList(), recPage.SystemRecommendations, recPage.WeakTopics.Take(4).ToList(),
                latest is null ? null : (latest.PublicId, latest.TestTitleSnapshot, latest.CompletedAt ?? DateTime.UtcNow),
                await plans.GetActiveAsync(userId), recPage.HasConsent, availability.IsAvailable, recPage.HasEnrollments),
            CompletedCourseIds = completedCourseIds,
            Gamification = await gamification.GetSummaryAsync(userId),
            NextAction = await FindNextActionAsync(userId, enrollments.Where(x => !completedCourseIds.Contains(x.CourseId) && progressMap[x.CourseId] < 100).Select(x => x.CourseId).ToList(), pending),
            Courses = enrollments.Select(x => new StudentCourseProgress(x.CourseId, x.Title, x.Slug, progressMap[x.CourseId], x.EnrolledAt)).ToList(),
            RecentAttempts = await completedAttempts.AsNoTracking().OrderByDescending(x => x.SubmittedAt).Take(5).ToListAsync(),
            RecentSubmissions = await db.Submissions.AsNoTracking().Where(x => x.StudentId == userId).Include(x => x.Assignment)
                .OrderByDescending(x => x.SubmittedAt).Take(5).ToListAsync(),
            PendingAssignments = pending,
            RecentEvents = await db.AnalyticsEvents.AsNoTracking().Where(x => x.UserId == userId).OrderByDescending(x => x.OccurredAt).Take(8).ToListAsync(),
            CompletedAttempts = await completedAttempts.CountAsync(),
            PassedAttempts = await completedAttempts.CountAsync(x => x.Passed),
            CompletedResources = await db.ResourceProgress.CountAsync(x => x.StudentId == userId)
        });
    }

    /// <summary>
    /// Келесі әрекет: оқылып жатқан курстағы бірінші аяқталмаған міндетті материал; болмаса — тапсырылмаған тапсырма;
    /// болмаса — каталог. Тек нақты деректерден.
    /// </summary>
    private async Task<NextAction> FindNextActionAsync(string userId, IReadOnlyList<int> activeCourseIds, IReadOnlyList<PendingAssignment> pending)
    {
        if (activeCourseIds.Count > 0)
        {
            var next = await db.Resources.AsNoTracking()
                .Where(x => activeCourseIds.Contains(x.Topic.CourseId) && x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published
                            && x.IsRequired && !x.ProgressRecords.Any(p => p.StudentId == userId))
                .OrderBy(x => x.Topic.CourseId == activeCourseIds[0] ? 0 : 1).ThenBy(x => x.Topic.Order).ThenBy(x => x.Order)
                .Select(x => new { x.Id, x.Title, CourseTitle = x.Topic.Course.Title })
                .FirstOrDefaultAsync();
            if (next is not null)
                return new NextAction($"Келесі сабақ: {next.Title}", $"{next.CourseTitle} · аяқтасаңыз +{xp.AmountFor(XpRuleCodes.ResourceCompleted)} XP", "Student", "Learning", "Resource", next.Id);
        }
        if (pending.Count > 0)
            return new NextAction($"Тапсырма: {pending[0].Title}", $"{pending[0].CourseTitle} · жоғары баға алсаңыз +{xp.AmountFor(XpRuleCodes.AssignmentPassed)} XP", "Student", "Assignments", "Details", pending[0].Id);
        return new NextAction("Жаңа курс таңдаңыз", "Каталогтан курсқа тіркеліп, оқуды бастаңыз.", "", "Courses", "Index", null);
    }
}
