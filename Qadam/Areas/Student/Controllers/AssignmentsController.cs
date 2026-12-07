using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Services.Common;
using Qadam.Services.Interfaces;
using Qadam.ViewModels.Assignments;
using Qadam.ViewModels.Student;

namespace Qadam.Areas.Student.Controllers;

[Area("Student"), Authorize(Roles = "Student")]
public sealed class AssignmentsController(ApplicationDbContext db, IAssignmentService assignments) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index()
    {
        var courseIds = db.Enrollments.Where(x => x.StudentId == UserId).Select(x => x.CourseId);
        var list = await db.Assignments.AsNoTracking().Include(x => x.Course)
            .Where(x => courseIds.Contains(x.CourseId) && x.Status == AssignmentStatus.Published && x.Course.Status == PublicationStatus.Published)
            .OrderBy(x => x.DueDate == null).ThenBy(x => x.DueDate).ToListAsync();
        var ids = list.Select(x => x.Id).ToList();
        var submissions = await db.Submissions.AsNoTracking().Where(x => x.StudentId == UserId && ids.Contains(x.AssignmentId)).ToListAsync();
        return View(list.Select(a => new StudentAssignmentRow
        {
            Assignment = a,
            Latest = submissions.Where(s => s.AssignmentId == a.Id).OrderByDescending(s => s.Revision).FirstOrDefault()
        }).ToList());
    }

    public async Task<IActionResult> Details(int id)
    {
        var assignment = await db.Assignments.AsNoTracking().Include(x => x.Course)
            .SingleOrDefaultAsync(x => x.Id == id && x.Status == AssignmentStatus.Published && x.Course.Status == PublicationStatus.Published);
        if (assignment is null) return NotFound();
        if (!await db.Enrollments.AnyAsync(x => x.CourseId == assignment.CourseId && x.StudentId == UserId)) return Forbid();
        var submissions = await db.Submissions.AsNoTracking().Where(x => x.AssignmentId == id && x.StudentId == UserId).OrderByDescending(x => x.Revision).ToListAsync();
        var latest = submissions.FirstOrDefault();
        string? reason = null;
        if (latest is not null && latest.Status != SubmissionStatus.RevisionRequired) reason = "Жауап жіберілген. Оқытушы қайта тапсыруды сұраса, жаңа нұсқа жібере аласыз.";
        else if (latest is null && assignment.DueDate.HasValue && DateTime.UtcNow > assignment.DueDate.Value) reason = "Тапсыру мерзімі өтіп кетті.";
        return View(new AssignmentDetailsViewModel { Assignment = assignment, Submissions = submissions, CanSubmit = reason is null, CannotSubmitReason = reason });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(SubmissionInputModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage));
            return RedirectToAction(nameof(Details), new { id = model.AssignmentId });
        }
        try
        {
            await assignments.SubmitAsync(model.AssignmentId, UserId, model.TextAnswer, model.CodeAnswer, model.RepositoryUrl);
            TempData["Success"] = "Тапсырма жіберілді. Оқытушы бағалағаннан кейін нәтиже осында көрінеді.";
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule()) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id = model.AssignmentId });
    }
}
