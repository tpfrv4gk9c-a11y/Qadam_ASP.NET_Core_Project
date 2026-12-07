using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Common;
using Qadam.Services.Common;
using Qadam.Services.Interfaces;
using Qadam.ViewModels.Admin;

namespace Qadam.Areas.Admin.Controllers;

/// <summary>Admin курстарды көреді және модерация үшін күйін өзгертеді (жариялаудан алу / архивтеу / қалпына келтіру).</summary>
[Area("Admin"), Authorize(Roles = Roles.Admin)]
public sealed class CoursesController(ApplicationDbContext db, IAnalyticsService analytics) : Controller
{
    public async Task<IActionResult> Index(PublicationStatus? status)
    {
        var query = db.Courses.AsNoTracking();
        if (status.HasValue && Enum.IsDefined(status.Value)) query = query.Where(x => x.Status == status);
        ViewBag.Status = status;
        return View(await query.OrderByDescending(x => x.CreatedAt)
            .Select(x => new AdminCourseRow(x.Id, x.Title, x.Slug, x.Teacher.FullName, x.Status, x.Enrollments.Count, x.CreatedAt)).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, PublicationStatus status)
    {
        if (!Enum.IsDefined(status)) return BadRequest();
        var course = await db.Courses.SingleOrDefaultAsync(x => x.Id == id);
        if (course is null) return NotFound();
        if (status == PublicationStatus.Published && !await db.Resources.AnyAsync(x => x.Topic.CourseId == id && x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published))
        {
            TempData["Error"] = "Жарияланған материалы жоқ курсты жариялауға болмайды.";
            return RedirectToAction(nameof(Index));
        }
        var previous = course.Status;
        course.Status = status;
        if (status == PublicationStatus.Published) course.PublishedAt ??= DateTime.UtcNow;
        await analytics.StageAsync(AnalyticsEventKeys.Audit("course-status"), User.FindFirstValue(ClaimTypes.NameIdentifier)!, AnalyticsEventTypes.CourseStatusChanged,
            "Course", id.ToString(), new { from = previous.ToString(), to = status.ToString() });
        await db.SaveChangesAsync();
        TempData["Success"] = $"«{course.Title}» күйі: {status.ToDisplay()}.";
        return RedirectToAction(nameof(Index));
    }
}
