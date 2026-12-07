using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Common;
using Qadam.Services.Analytics;
using Qadam.ViewModels.Admin;

namespace Qadam.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public sealed class DashboardController(ApplicationDbContext db, IAdminAnalyticsService analytics) : Controller
{
    public async Task<IActionResult> Index()
    {
        int CountInRole(string role) => db.UserRoles.Count(x => x.RoleId == db.Roles.Where(r => r.Name == role).Select(r => r.Id).FirstOrDefault());
        return View(new AdminDashboardViewModel
        {
            Users = await db.Users.CountAsync(),
            Students = CountInRole(Roles.Student),
            Teachers = CountInRole(Roles.Teacher),
            Courses = await db.Courses.CountAsync(),
            PublishedCourses = await db.Courses.CountAsync(x => x.Status == PublicationStatus.Published),
            Enrollments = await db.Enrollments.CountAsync(),
            Attempts = await db.TestAttempts.CountAsync(x => x.IsCompleted),
            Submissions = await db.Submissions.CountAsync(),
            Analytics = await analytics.GetAsync(),
            RecentEvents = await db.AnalyticsEvents.AsNoTracking().Include(x => x.User).OrderByDescending(x => x.OccurredAt).Take(20).ToListAsync()
        });
    }
}
