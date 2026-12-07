using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Services.Common;
using Qadam.ViewModels.Learning;

namespace Qadam.Areas.Teacher.Controllers;

/// <summary>Тақырыптар мен материалдарды басқару: құру, өзгерту, ретін ауыстыру, жариялау/архивтеу.</summary>
public sealed class ContentController(ApplicationDbContext db) : TeacherControllerBase(db)
{
    public async Task<IActionResult> Manage(int courseId)
    {
        var course = await Db.Courses.AsNoTracking()
            .Include(x => x.Topics.OrderBy(t => t.Order)).ThenInclude(x => x.Resources.OrderBy(r => r.Order))
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.Id == courseId && x.TeacherId == UserId);
        return course is null ? NotFound() : View(course);
    }

    // ---------- Тақырыптар ----------

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddTopic(int courseId, TopicInputModel model)
    {
        if (!await OwnsCourseAsync(courseId)) return NotFound();
        if (!ModelState.IsValid) { TempData["Error"] = ModelErrors(); return RedirectToAction(nameof(Manage), new { courseId }); }
        var order = (await Db.Topics.Where(x => x.CourseId == courseId).MaxAsync(x => (int?)x.Order) ?? 0) + 1;
        Db.Topics.Add(new Topic { CourseId = courseId, Title = model.Title.Trim(), Description = Clean(model.Description), Order = order, Status = PublicationStatus.Published });
        await Db.SaveChangesAsync();
        TempData["Success"] = "Тақырып қосылды.";
        return RedirectToAction(nameof(Manage), new { courseId });
    }

    [HttpGet]
    public async Task<IActionResult> EditTopic(int id)
    {
        var topic = await OwnedTopicAsync(id);
        if (topic is null) return NotFound();
        ViewBag.CourseId = topic.CourseId;
        return View(new TopicInputModel { Id = topic.Id, Title = topic.Title, Description = topic.Description });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditTopic(TopicInputModel model)
    {
        var topic = await OwnedTopicAsync(model.Id);
        if (topic is null) return NotFound();
        if (!ModelState.IsValid) { ViewBag.CourseId = topic.CourseId; return View(model); }
        topic.Title = model.Title.Trim();
        topic.Description = Clean(model.Description);
        await Db.SaveChangesAsync();
        TempData["Success"] = "Тақырып жаңартылды.";
        return RedirectToAction(nameof(Manage), new { courseId = topic.CourseId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetTopicStatus(int id, PublicationStatus status)
    {
        if (!Enum.IsDefined(status)) return BadRequest();
        var topic = await OwnedTopicAsync(id);
        if (topic is null) return NotFound();
        topic.Status = status;
        await Db.SaveChangesAsync();
        TempData["Success"] = $"Тақырып күйі: {status.ToDisplay()}.";
        return RedirectToAction(nameof(Manage), new { courseId = topic.CourseId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveTopic(int id, bool up)
    {
        var topic = await OwnedTopicAsync(id);
        if (topic is null) return NotFound();
        var neighbour = up
            ? await Db.Topics.Where(x => x.CourseId == topic.CourseId && x.Order < topic.Order).OrderByDescending(x => x.Order).FirstOrDefaultAsync()
            : await Db.Topics.Where(x => x.CourseId == topic.CourseId && x.Order > topic.Order).OrderBy(x => x.Order).FirstOrDefaultAsync();
        if (neighbour is not null) await SwapOrderAsync(topic, neighbour, x => x.Order, (x, v) => x.Order = v);
        return RedirectToAction(nameof(Manage), new { courseId = topic.CourseId });
    }

    // ---------- Материалдар ----------

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddResource(ResourceInputModel model)
    {
        var topic = await OwnedTopicAsync(model.TopicId);
        if (topic is null) return NotFound();
        ValidateResource(model);
        if (!ModelState.IsValid) { TempData["Error"] = ModelErrors(); return RedirectToAction(nameof(Manage), new { courseId = topic.CourseId }); }
        var order = (await Db.Resources.Where(x => x.TopicId == topic.Id).MaxAsync(x => (int?)x.Order) ?? 0) + 1;
        Db.Resources.Add(new Resource
        {
            TopicId = topic.Id, Title = model.Title.Trim(), Type = model.Type, Content = Clean(model.Content),
            ExternalUrl = Clean(model.ExternalUrl), Order = order, IsRequired = model.IsRequired, Status = PublicationStatus.Published
        });
        await Db.SaveChangesAsync();
        TempData["Success"] = "Материал қосылды.";
        return RedirectToAction(nameof(Manage), new { courseId = topic.CourseId });
    }

    [HttpGet]
    public async Task<IActionResult> EditResource(int id)
    {
        var r = await OwnedResourceAsync(id);
        if (r is null) return NotFound();
        ViewBag.CourseId = r.Topic.CourseId;
        return View(new ResourceInputModel { Id = r.Id, TopicId = r.TopicId, Title = r.Title, Type = r.Type, Content = r.Content, ExternalUrl = r.ExternalUrl, IsRequired = r.IsRequired });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditResource(ResourceInputModel model)
    {
        var r = await OwnedResourceAsync(model.Id);
        if (r is null) return NotFound();
        ValidateResource(model);
        if (!ModelState.IsValid) { ViewBag.CourseId = r.Topic.CourseId; return View(model); }
        r.Title = model.Title.Trim(); r.Type = model.Type; r.Content = Clean(model.Content); r.ExternalUrl = Clean(model.ExternalUrl); r.IsRequired = model.IsRequired;
        await Db.SaveChangesAsync();
        TempData["Success"] = "Материал жаңартылды.";
        return RedirectToAction(nameof(Manage), new { courseId = r.Topic.CourseId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetResourceStatus(int id, PublicationStatus status)
    {
        if (!Enum.IsDefined(status)) return BadRequest();
        var r = await OwnedResourceAsync(id);
        if (r is null) return NotFound();
        r.Status = status;
        await Db.SaveChangesAsync();
        TempData["Success"] = $"Материал күйі: {status.ToDisplay()}.";
        return RedirectToAction(nameof(Manage), new { courseId = r.Topic.CourseId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveResource(int id, bool up)
    {
        var r = await OwnedResourceAsync(id);
        if (r is null) return NotFound();
        var neighbour = up
            ? await Db.Resources.Where(x => x.TopicId == r.TopicId && x.Order < r.Order).OrderByDescending(x => x.Order).FirstOrDefaultAsync()
            : await Db.Resources.Where(x => x.TopicId == r.TopicId && x.Order > r.Order).OrderBy(x => x.Order).FirstOrDefaultAsync();
        if (neighbour is not null) await SwapOrderAsync(r, neighbour, x => x.Order, (x, v) => x.Order = v);
        return RedirectToAction(nameof(Manage), new { courseId = r.Topic.CourseId });
    }

    private void ValidateResource(ResourceInputModel model)
    {
        if (!Enum.IsDefined(model.Type)) { ModelState.AddModelError(nameof(model.Type), "Материал түрі қате."); return; }
        if (model.Type is ResourceType.TextLesson or ResourceType.CodeExample)
        {
            if (string.IsNullOrWhiteSpace(model.Content)) ModelState.AddModelError(nameof(model.Content), "Мәтіндік сабақ пен код мысалына мазмұн қажет.");
            if (!string.IsNullOrWhiteSpace(model.ExternalUrl) && !UrlSafety.IsSafeHttpUrl(model.ExternalUrl)) ModelState.AddModelError(nameof(model.ExternalUrl), "Тек http/https URL рұқсат етіледі.");
        }
        else if (!UrlSafety.IsSafeHttpUrl(model.ExternalUrl))
        {
            ModelState.AddModelError(nameof(model.ExternalUrl), "Видео, құжат және сыртқы сілтеме үшін http/https URL міндетті.");
        }
    }

    private Task<Topic?> OwnedTopicAsync(int id) => Db.Topics.SingleOrDefaultAsync(x => x.Id == id && x.Course.TeacherId == UserId);
    private Task<Resource?> OwnedResourceAsync(int id) => Db.Resources.Include(x => x.Topic).SingleOrDefaultAsync(x => x.Id == id && x.Topic.Course.TeacherId == UserId);
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
