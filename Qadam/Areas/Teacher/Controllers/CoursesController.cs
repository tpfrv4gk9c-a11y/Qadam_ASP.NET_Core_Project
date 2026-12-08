using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Services.Common;
using Qadam.Services.Interfaces;
using Qadam.ViewModels.Courses;
using Qadam.ViewModels.Teacher;

namespace Qadam.Areas.Teacher.Controllers;

public sealed partial class CoursesController(ApplicationDbContext db, IProgressService progress) : TeacherControllerBase(db)
{
    public async Task<IActionResult> Index()
    {
        var courses = await Db.Courses.AsNoTracking().Where(x => x.TeacherId == UserId)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new TeacherCourseRow(x.Id, x.Title, x.Slug, x.Category.Name, x.Status, x.Enrollments.Count,
                x.Topics.SelectMany(t => t.Resources).Count(r => r.Status == PublicationStatus.Published), x.Tests.Count, x.Assignments.Count))
            .ToListAsync();
        return View(courses);
    }

    [HttpGet]
    public async Task<IActionResult> Create() { await LoadCategoriesAsync(); return View(new CourseEditViewModel()); }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CourseEditViewModel model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid) { await LoadCategoriesAsync(); return View(model); }
        var course = new Course
        {
            Title = model.Title.Trim(), Slug = await UniqueSlugAsync(model.Title), ShortDescription = model.ShortDescription.Trim(),
            Description = model.Description.Trim(), CategoryId = model.CategoryId, Difficulty = model.Difficulty,
            CoverImage = string.IsNullOrWhiteSpace(model.CoverImage) ? null : model.CoverImage.Trim(), TeacherId = UserId, Status = PublicationStatus.Draft
        };
        Db.Courses.Add(course);
        await Db.SaveChangesAsync();
        TempData["Success"] = "Курс жоба күйінде құрылды. Енді тақырып пен материал қосыңыз.";
        return RedirectToAction("Manage", "Content", new { courseId = course.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await OwnedCourseAsync(id);
        if (c is null) return NotFound();
        await LoadCategoriesAsync();
        return View(new CourseEditViewModel { Id = c.Id, Title = c.Title, ShortDescription = c.ShortDescription, Description = c.Description, CategoryId = c.CategoryId, Difficulty = c.Difficulty, CoverImage = c.CoverImage });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CourseEditViewModel model)
    {
        var course = await OwnedCourseAsync(model.Id);
        if (course is null) return NotFound();
        await ValidateAsync(model);
        if (!ModelState.IsValid) { await LoadCategoriesAsync(); return View(model); }
        course.Title = model.Title.Trim(); course.ShortDescription = model.ShortDescription.Trim(); course.Description = model.Description.Trim();
        course.CategoryId = model.CategoryId; course.Difficulty = model.Difficulty;
        course.CoverImage = string.IsNullOrWhiteSpace(model.CoverImage) ? null : model.CoverImage.Trim();
        await Db.SaveChangesAsync();
        TempData["Success"] = "Курс жаңартылды.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id)
    {
        var course = await OwnedCourseAsync(id);
        if (course is null) return NotFound();
        var hasContent = await Db.Resources.AnyAsync(x => x.Topic.CourseId == id && x.Status == PublicationStatus.Published && x.Topic.Status == PublicationStatus.Published);
        if (!hasContent)
        {
            TempData["Error"] = "Жариялау үшін курста кемінде бір жарияланған тақырып және ондағы жарияланған материал болуы керек.";
            return RedirectToAction(nameof(Index));
        }
        course.Status = PublicationStatus.Published;
        course.PublishedAt ??= DateTime.UtcNow;
        await Db.SaveChangesAsync();
        TempData["Success"] = "Курс жарияланды және каталогта көрінеді.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unpublish(int id) => await SetStatusAsync(id, PublicationStatus.Draft, "Курс жариялаудан алынды (жоба күйі). Студенттер оны уақытша көрмейді.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id) => await SetStatusAsync(id, PublicationStatus.Archived, "Курс архивке жіберілді.");

    public async Task<IActionResult> Students(int id)
    {
        var course = await Db.Courses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.TeacherId == UserId);
        if (course is null) return NotFound();
        var enrollments = await Db.Enrollments.AsNoTracking().Where(x => x.CourseId == id).Include(x => x.Student).OrderBy(x => x.Student.FullName).ToListAsync();
        var rows = new List<CourseStudentRow>();
        foreach (var e in enrollments)
        {
            var percentages = await Db.TestAttempts.Where(x => x.StudentId == e.StudentId && x.IsCompleted && x.Test.CourseId == id).Select(x => x.Percentage).ToListAsync();
            rows.Add(new CourseStudentRow(e.Student.FullName, e.Student.Email ?? string.Empty, e.EnrolledAt,
                await progress.GetCourseProgressAsync(id, e.StudentId),
                percentages.Count,
                percentages.Count > 0 ? Math.Round(percentages.Average(), 1) : null,
                await Db.Submissions.CountAsync(x => x.StudentId == e.StudentId && x.Assignment.CourseId == id)));
        }
        ViewBag.CourseTitle = course.Title;
        return View(rows);
    }

    private async Task<IActionResult> SetStatusAsync(int id, PublicationStatus status, string message)
    {
        var course = await OwnedCourseAsync(id);
        if (course is null) return NotFound();
        course.Status = status;
        await Db.SaveChangesAsync();
        TempData["Success"] = message;
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(CourseEditViewModel model)
    {
        if (!Enum.IsDefined(model.Difficulty)) ModelState.AddModelError(nameof(model.Difficulty), "Деңгей қате.");
        if (!await Db.CourseCategories.AnyAsync(x => x.Id == model.CategoryId)) ModelState.AddModelError(nameof(model.CategoryId), "Санат табылмады.");
        if (!string.IsNullOrWhiteSpace(model.CoverImage) && !UrlSafety.IsSafeHttpUrl(model.CoverImage)) ModelState.AddModelError(nameof(model.CoverImage), "Тек http/https URL рұқсат етіледі.");
    }

    private async Task LoadCategoriesAsync() =>
        ViewBag.Categories = new SelectList(await Db.CourseCategories.AsNoTracking().OrderBy(x => x.Name).ToListAsync(), "Id", "Name");

    private async Task<string> UniqueSlugAsync(string title)
    {
        var baseSlug = SlugRegex().Replace(title.Trim().ToLowerInvariant(), "-").Trim('-');
        if (string.IsNullOrWhiteSpace(baseSlug)) baseSlug = "course";
        if (baseSlug.Length > 180) baseSlug = baseSlug[..180].Trim('-');
        var slug = baseSlug; var n = 2;
        while (await Db.Courses.AnyAsync(x => x.Slug == slug)) slug = $"{baseSlug}-{n++}";
        return slug;
    }

    [GeneratedRegex(@"[^a-z0-9а-яәіңғүұқөһё]+")]
    private static partial Regex SlugRegex();
}
