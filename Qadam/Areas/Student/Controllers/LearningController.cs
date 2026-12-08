using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Services.Common;
using Qadam.Services.Gamification;
using Qadam.Services.Interfaces;
using Qadam.ViewModels.Student;

namespace Qadam.Areas.Student.Controllers;

/// <summary>
/// Студент тек өзі тіркелген, жарияланған курстың жарияланған тақырыптары мен материалдарын көреді.
/// Draft/Archived контентті ID арқылы ашу 404 береді.
/// </summary>
[Area("Student"), Authorize(Roles = "Student")]
public sealed class LearningController(ApplicationDbContext db, IProgressService progress) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Course(int id)
    {
        var course = await db.Courses.AsNoTracking()
            .Include(x => x.Topics.Where(t => t.Status == PublicationStatus.Published).OrderBy(t => t.Order))
            .ThenInclude(x => x.Resources.Where(r => r.Status == PublicationStatus.Published).OrderBy(r => r.Order))
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.Id == id && x.Status == PublicationStatus.Published);
        if (course is null) return NotFound();
        if (!await db.Enrollments.AnyAsync(x => x.CourseId == id && x.StudentId == UserId))
        {
            TempData["Error"] = "Материалдарды көру үшін курсқа тіркеліңіз.";
            return RedirectToAction("Details", "Courses", new { area = "", slug = course.Slug });
        }

        var tests = await db.Tests.AsNoTracking()
            .Where(x => x.CourseId == id && x.Status == PublicationStatus.Published && (x.TopicId == null || x.Topic!.Status == PublicationStatus.Published))
            .Include(x => x.Questions).OrderBy(x => x.Id).ToListAsync();
        var testIds = tests.Select(x => x.Id).ToList();
        var attempts = await db.TestAttempts.AsNoTracking().Where(x => x.StudentId == UserId && x.IsCompleted && testIds.Contains(x.TestId)).ToListAsync();
        var assignments = await db.Assignments.AsNoTracking().Where(x => x.CourseId == id && x.Status == AssignmentStatus.Published).OrderBy(x => x.DueDate).ToListAsync();
        var assignmentIds = assignments.Select(x => x.Id).ToList();
        var submissions = await db.Submissions.AsNoTracking().Where(x => x.StudentId == UserId && assignmentIds.Contains(x.AssignmentId)).ToListAsync();

        return View(new LearningCourseViewModel
        {
            Course = course,
            CompletedResourceIds = (await db.ResourceProgress.AsNoTracking().Where(x => x.StudentId == UserId && x.Resource.Topic.CourseId == id).Select(x => x.ResourceId).ToListAsync()).ToHashSet(),
            Progress = await progress.GetCourseProgressAsync(id, UserId),
            Tests = tests,
            Assignments = assignments,
            BestAttempts = attempts.GroupBy(x => x.TestId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Percentage).First()),
            LatestSubmissions = submissions.GroupBy(x => x.AssignmentId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Revision).First())
        });
    }

    public async Task<IActionResult> Resource(int id)
    {
        var resource = await db.Resources.AsNoTracking().Include(x => x.Topic).ThenInclude(x => x.Course)
            .SingleOrDefaultAsync(x => x.Id == id && x.Status == PublicationStatus.Published
                                       && x.Topic.Status == PublicationStatus.Published
                                       && x.Topic.Course.Status == PublicationStatus.Published);
        if (resource is null) return NotFound();
        var courseId = resource.Topic.CourseId;
        if (!await db.Enrollments.AnyAsync(x => x.CourseId == courseId && x.StudentId == UserId)) return Forbid();

        var outline = await db.Resources.AsNoTracking()
            .Where(x => x.Topic.CourseId == courseId && x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published)
            .OrderBy(x => x.Topic.Order).ThenBy(x => x.Order)
            .Select(x => new { x.Id, x.Title, x.Type, x.TopicId, TopicTitle = x.Topic.Title, TopicOrder = x.Topic.Order }).ToListAsync();
        var ordered = outline.Select(x => new ResourceNavItem(x.Id, x.Title)).ToList();
        var completed = (await db.ResourceProgress.AsNoTracking().Where(x => x.StudentId == UserId && x.Resource.Topic.CourseId == courseId)
            .Select(x => x.ResourceId).ToListAsync()).ToHashSet();
        var index = ordered.FindIndex(x => x.Id == id);
        return View(new LessonViewModel
        {
            Resource = resource,
            Curriculum = outline.GroupBy(x => new { x.TopicId, x.TopicTitle, x.TopicOrder })
                .Select(g => new CurriculumTopic(g.Key.TopicId, g.Key.TopicOrder, g.Key.TopicTitle,
                    g.Select(x => new CurriculumItem(x.Id, x.Title, x.Type, completed.Contains(x.Id))).ToList()))
                .ToList(),
            Previous = index > 0 ? ordered[index - 1] : null,
            Next = index >= 0 && index < ordered.Count - 1 ? ordered[index + 1] : null,
            IsCompleted = await db.ResourceProgress.AnyAsync(x => x.ResourceId == id && x.StudentId == UserId),
            CourseProgress = await progress.GetCourseProgressAsync(courseId, UserId),
            Position = index + 1,
            Total = ordered.Count
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(int id)
    {
        try
        {
            var created = await progress.CompleteResourceAsync(id, UserId);
            if (!created)
            {
                TempData["Success"] = "Бұл материал бұрын аяқталған.";
            }
            else
            {
                // Тек ledger-дегі нақты жазба көрсетіледі (жалған XP жоқ).
                var source = id.ToString();
                var awarded = await db.XpEvents.AsNoTracking()
                    .Where(x => x.UserId == UserId && x.RuleCode == XpRuleCodes.ResourceCompleted && x.SourceId == source)
                    .Select(x => (int?)x.Points).FirstOrDefaultAsync();
                TempData["Success"] = awarded is { } xp ? $"Материал аяқталды деп белгіленді. +{xp} XP алдыңыз." : "Материал аяқталды деп белгіленді.";
                if (awarded is { } points) TempData["XpToast"] = points;
            }
        }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule()) { return NotFound(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        return RedirectToAction(nameof(Resource), new { id });
    }
}
