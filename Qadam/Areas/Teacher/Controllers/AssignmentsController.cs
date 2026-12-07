using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Services.Common;
using Qadam.Services.Interfaces;
using Qadam.ViewModels.Assignments;

namespace Qadam.Areas.Teacher.Controllers;

/// <summary>Тапсырмаларды басқару және бағалау. Студент коды серверде ешқашан орындалмайды — тек мәтін ретінде көрсетіледі.</summary>
public sealed class AssignmentsController(ApplicationDbContext db, IAssignmentService service) : TeacherControllerBase(db)
{
    public async Task<IActionResult> Index(int courseId)
    {
        var course = await OwnedCourseAsync(courseId);
        if (course is null) return NotFound();
        ViewBag.Course = course;
        await LoadTopicsAsync(courseId);
        return View(await Db.Assignments.AsNoTracking().Where(x => x.CourseId == courseId).Include(x => x.Submissions).Include(x => x.Topic)
            .OrderBy(x => x.Id).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int courseId, AssignmentInputModel model)
    {
        if (!await OwnsCourseAsync(courseId)) return NotFound();
        await ValidateTopicAsync(courseId, model.TopicId);
        if (!ModelState.IsValid) { TempData["Error"] = ModelErrors(); return RedirectToAction(nameof(Index), new { courseId }); }
        Db.Assignments.Add(new Assignment
        {
            CourseId = courseId, TopicId = model.TopicId, Title = model.Title.Trim(), Description = model.Description.Trim(),
            Instructions = Clean(model.Instructions), MaxScore = model.MaxScore, DueDate = ToUtc(model.DueDate),
            Status = model.Publish ? AssignmentStatus.Published : AssignmentStatus.Draft
        });
        await Db.SaveChangesAsync();
        TempData["Success"] = model.Publish ? "Тапсырма құрылды және жарияланды." : "Тапсырма draft күйінде құрылды.";
        return RedirectToAction(nameof(Index), new { courseId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var a = await OwnedAssignmentAsync(id);
        if (a is null) return NotFound();
        await LoadTopicsAsync(a.CourseId);
        ViewBag.CourseId = a.CourseId;
        return View(new AssignmentInputModel { Id = a.Id, Title = a.Title, Description = a.Description, Instructions = a.Instructions, TopicId = a.TopicId, MaxScore = a.MaxScore, DueDate = a.DueDate, Publish = a.Status == AssignmentStatus.Published });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AssignmentInputModel model)
    {
        var a = await OwnedAssignmentAsync(model.Id);
        if (a is null) return NotFound();
        await ValidateTopicAsync(a.CourseId, model.TopicId);
        var maxGiven = await Db.Submissions.Where(x => x.AssignmentId == a.Id && x.Score != null).MaxAsync(x => x.Score);
        if (maxGiven.HasValue && model.MaxScore < maxGiven.Value)
            ModelState.AddModelError(nameof(model.MaxScore), $"Максимум балл бұрын қойылған бағадан ({maxGiven}) кем болмауы керек.");
        if (!ModelState.IsValid) { await LoadTopicsAsync(a.CourseId); ViewBag.CourseId = a.CourseId; return View(model); }
        a.Title = model.Title.Trim(); a.Description = model.Description.Trim(); a.Instructions = Clean(model.Instructions);
        a.TopicId = model.TopicId; a.MaxScore = model.MaxScore; a.DueDate = ToUtc(model.DueDate);
        await Db.SaveChangesAsync();
        TempData["Success"] = "Тапсырма жаңартылды.";
        return RedirectToAction(nameof(Index), new { courseId = a.CourseId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, AssignmentStatus status)
    {
        if (!Enum.IsDefined(status)) return BadRequest();
        var a = await OwnedAssignmentAsync(id);
        if (a is null) return NotFound();
        a.Status = status;
        await Db.SaveChangesAsync();
        TempData["Success"] = $"Тапсырма күйі: {status.ToDisplay()}.";
        return RedirectToAction(nameof(Index), new { courseId = a.CourseId });
    }

    public async Task<IActionResult> Submissions(int id)
    {
        var assignment = await Db.Assignments.AsNoTracking().Include(x => x.Course).SingleOrDefaultAsync(x => x.Id == id && x.Course.TeacherId == UserId);
        if (assignment is null) return NotFound();
        ViewBag.Assignment = assignment;
        return View(await Db.Submissions.AsNoTracking().Where(x => x.AssignmentId == id).Include(x => x.Student).Include(x => x.GradedBy)
            .OrderBy(x => x.Student.FullName).ThenByDescending(x => x.Revision).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Grade(GradeInputModel model)
    {
        var assignmentId = await Db.Submissions.Where(x => x.Id == model.SubmissionId && x.Assignment.Course.TeacherId == UserId).Select(x => (int?)x.AssignmentId).SingleOrDefaultAsync();
        if (assignmentId is null) return NotFound();
        if (!ModelState.IsValid)
        {
            TempData["Error"] = ModelErrors();
            return RedirectToAction(nameof(Submissions), new { id = assignmentId });
        }
        try
        {
            await service.GradeAsync(model.SubmissionId, UserId, model.Score, model.Feedback, model.RevisionRequired);
            TempData["Success"] = model.RevisionRequired ? "Баға сақталды, студентке қайта тапсыру мүмкіндігі берілді." : "Баға сақталды.";
        }
        catch (UnauthorizedAccessException) { return NotFound(); }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule()) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Submissions), new { id = assignmentId });
    }

    private async Task ValidateTopicAsync(int courseId, int? topicId)
    {
        if (topicId.HasValue && !await Db.Topics.AnyAsync(x => x.Id == topicId && x.CourseId == courseId))
            ModelState.AddModelError("TopicId", "Тақырып бұл курсқа тиесілі емес.");
    }

    private async Task LoadTopicsAsync(int courseId) =>
        ViewBag.Topics = new SelectList(await Db.Topics.AsNoTracking().Where(x => x.CourseId == courseId).OrderBy(x => x.Order).ToListAsync(), "Id", "Title");

    private Task<Assignment?> OwnedAssignmentAsync(int id) => Db.Assignments.SingleOrDefaultAsync(x => x.Id == id && x.Course.TeacherId == UserId);
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static DateTime? ToUtc(DateTime? value) => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null;
}
