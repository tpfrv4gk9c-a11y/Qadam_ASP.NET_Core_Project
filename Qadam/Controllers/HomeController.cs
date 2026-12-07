using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;

namespace Qadam.Controllers;

public class HomeController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        // Басты беттегі сандар — тек деректер базасындағы нақты жарияланған контент.
        ViewBag.Courses = await db.Courses.CountAsync(x => x.Status == PublicationStatus.Published);
        ViewBag.Lessons = await db.Resources.CountAsync(x => x.Status == PublicationStatus.Published
                                                             && x.Topic.Status == PublicationStatus.Published
                                                             && x.Topic.Course.Status == PublicationStatus.Published);
        ViewBag.Tests = await db.Tests.CountAsync(x => x.Status == PublicationStatus.Published && x.Course.Status == PublicationStatus.Published);
        ViewBag.Assignments = await db.Assignments.CountAsync(x => x.Status == AssignmentStatus.Published && x.Course.Status == PublicationStatus.Published);
        return View();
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
