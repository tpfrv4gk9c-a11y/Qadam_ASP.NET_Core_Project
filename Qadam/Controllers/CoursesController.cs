using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Common;
using Qadam.Services.Common;
using Qadam.Services.Interfaces;
using Qadam.ViewModels.Courses;

namespace Qadam.Controllers;

/// <summary>Public каталог: тек жарияланған курстар, тақырыптар және материалдар көрінеді.</summary>
public sealed class CoursesController(ApplicationDbContext db, IEnrollmentService enrollments) : Controller
{
    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Index([FromQuery] CatalogQueryViewModel query)
    {
        if (!ModelState.IsValid) query = new CatalogQueryViewModel();
        if (query.Difficulty.HasValue && !Enum.IsDefined(query.Difficulty.Value)) query.Difficulty = null;
        var courses = db.Courses.AsNoTracking().Where(x => x.Status == PublicationStatus.Published);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            courses = courses.Where(x => x.Title.Contains(term) || x.ShortDescription.Contains(term) || x.Description.Contains(term));
        }
        if (query.CategoryId.HasValue) courses = courses.Where(x => x.CategoryId == query.CategoryId);
        if (query.Difficulty.HasValue) courses = courses.Where(x => x.Difficulty == query.Difficulty);
        query.Sort = query.Sort is "title" or "oldest" or "popular" ? query.Sort : "newest";
        courses = query.Sort switch
        {
            "title" => courses.OrderBy(x => x.Title),
            "oldest" => courses.OrderBy(x => x.PublishedAt).ThenBy(x => x.Id),
            "popular" => courses.OrderByDescending(x => x.Enrollments.Count).ThenBy(x => x.Title),
            _ => courses.OrderByDescending(x => x.PublishedAt).ThenByDescending(x => x.Id)
        };

        var total = await courses.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)CatalogQueryViewModel.PageSize));
        query.Page = Math.Clamp(query.Page, 1, totalPages);
        var items = await courses
            .Skip((query.Page - 1) * CatalogQueryViewModel.PageSize).Take(CatalogQueryViewModel.PageSize)
            .Select(x => new CatalogItemViewModel
            {
                Course = x,
                CategoryName = x.Category.Name,
                TeacherName = x.Teacher.FullName,
                Topics = x.Topics.Count(t => t.Status == PublicationStatus.Published),
                Lessons = x.Topics.Where(t => t.Status == PublicationStatus.Published).SelectMany(t => t.Resources).Count(r => r.Status == PublicationStatus.Published),
                Tests = x.Tests.Count(t => t.Status == PublicationStatus.Published),
                Students = x.Enrollments.Count
            })
            .ToListAsync();
        var categories = await db.CourseCategories.AsNoTracking().OrderBy(x => x.Name).ToListAsync();

        return View(new CatalogViewModel { Query = query, Items = items, Categories = categories, TotalCount = total, TotalPages = totalPages });
    }

    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Details(string slug)
    {
        var course = await db.Courses.AsNoTracking().Include(x => x.Category).Include(x => x.Teacher)
            .Include(x => x.Topics.Where(t => t.Status == PublicationStatus.Published).OrderBy(t => t.Order))
            .ThenInclude(x => x.Resources.Where(r => r.Status == PublicationStatus.Published).OrderBy(r => r.Order))
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.Slug == slug && x.Status == PublicationStatus.Published);
        if (course is null) return NotFound();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return View(new CourseDetailsViewModel
        {
            Course = course,
            IsEnrolled = userId is not null && await db.Enrollments.AnyAsync(x => x.CourseId == course.Id && x.StudentId == userId),
            Tests = await db.Tests.CountAsync(x => x.CourseId == course.Id && x.Status == PublicationStatus.Published),
            Assignments = await db.Assignments.CountAsync(x => x.CourseId == course.Id && x.Status == AssignmentStatus.Published),
            Students = await db.Enrollments.CountAsync(x => x.CourseId == course.Id)
        });
    }

    [Authorize(Roles = Roles.Student), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int id)
    {
        try
        {
            var created = await enrollments.EnrollAsync(id, User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            TempData["Success"] = created ? "Курсқа сәтті тіркелдіңіз." : "Сіз бұл курсқа бұрын тіркелгенсіз.";
        }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule())
        {
            return NotFound();
        }
        return RedirectToAction("Course", "Learning", new { area = Roles.Student, id });
    }
}
