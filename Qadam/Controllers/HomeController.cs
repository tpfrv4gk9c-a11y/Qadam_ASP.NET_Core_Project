using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.ViewModels.Courses;

namespace Qadam.Controllers;

public class HomeController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        // Басты беттегі сандар мен курстар — тек деректер базасындағы нақты жарияланған контент.
        var featured = await db.Courses.AsNoTracking().Where(x => x.Status == PublicationStatus.Published)
            .OrderByDescending(x => x.Enrollments.Count).ThenBy(x => x.Title).Take(6)
            .Select(x => new CatalogItemViewModel
            {
                Course = x,
                CategoryName = x.Category.Name,
                TeacherName = x.Teacher.FullName,
                Topics = x.Topics.Count(t => t.Status == PublicationStatus.Published),
                Lessons = x.Topics.Where(t => t.Status == PublicationStatus.Published).SelectMany(t => t.Resources).Count(r => r.Status == PublicationStatus.Published),
                Tests = x.Tests.Count(t => t.Status == PublicationStatus.Published),
                Students = x.Enrollments.Count
            }).ToListAsync();
        return View(new HomeViewModel
        {
            Courses = await db.Courses.CountAsync(x => x.Status == PublicationStatus.Published),
            Lessons = await db.Resources.CountAsync(x => x.Status == PublicationStatus.Published
                                                         && x.Topic.Status == PublicationStatus.Published
                                                         && x.Topic.Course.Status == PublicationStatus.Published),
            Tests = await db.Tests.CountAsync(x => x.Status == PublicationStatus.Published && x.Course.Status == PublicationStatus.Published),
            Assignments = await db.Assignments.CountAsync(x => x.Status == AssignmentStatus.Published && x.Course.Status == PublicationStatus.Published),
            Featured = featured
        });
    }

    // Ескі статикалық беттердің URL-дері нақты контроллерлерге бағытталады (broken route қалмайды).
    public IActionResult Courses() => RedirectToActionPermanent("Index", "Courses");
    public IActionResult Login() => RedirectToActionPermanent("Login", "Account");
    public IActionResult Register() => RedirectToActionPermanent("Register", "Account");
    public IActionResult Games() => View();
    public IActionResult Assistant() => View();

    [Route("Home/Error")]
    public IActionResult Error() => View();

    [Route("Home/NotFoundPage")]
    public IActionResult NotFoundPage() => View();

    [Route("Home/Status/{code:int}")]
    public IActionResult Status(int code)
    {
        Response.StatusCode = code;
        ViewBag.Code = code;
        return View();
    }
}
