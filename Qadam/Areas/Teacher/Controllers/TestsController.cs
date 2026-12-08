using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.ViewModels.Tests;

namespace Qadam.Areas.Teacher.Controllers;

/// <summary>
/// Тест және сұрақтарды басқару. Сұрақтарды тек Draft күйіндегі тестте өзгертуге болады;
/// жарияланған тестті өзгерту үшін алдымен draft-қа қайтару керек. Басталған attempt-тер snapshot арқылы қорғалған.
/// </summary>
public sealed class TestsController(ApplicationDbContext db) : TeacherControllerBase(db)
{
    public async Task<IActionResult> Index(int courseId)
    {
        var course = await OwnedCourseAsync(courseId);
        if (course is null) return NotFound();
        ViewBag.Course = course;
        await LoadTopicsAsync(courseId);
        return View(await Db.Tests.AsNoTracking().Where(x => x.CourseId == courseId).Include(x => x.Questions).Include(x => x.Topic)
            .OrderBy(x => x.Id).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int courseId, TestInputModel model)
    {
        if (!await OwnsCourseAsync(courseId)) return NotFound();
        await ValidateTopicAsync(courseId, model.TopicId);
        if (!ModelState.IsValid) { TempData["Error"] = ModelErrors(); return RedirectToAction(nameof(Index), new { courseId }); }
        var test = new Test
        {
            CourseId = courseId, TopicId = model.TopicId, Title = model.Title.Trim(), Description = Clean(model.Description),
            PassingPercentage = model.PassingPercentage, TimeLimitMinutes = model.TimeLimitMinutes, Status = PublicationStatus.Draft
        };
        Db.Tests.Add(test);
        await Db.SaveChangesAsync();
        TempData["Success"] = "Тест жоба күйінде құрылды. Сұрақтар қосыңыз.";
        return RedirectToAction(nameof(Manage), new { id = test.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var test = await OwnedTestAsync(id);
        if (test is null) return NotFound();
        await LoadTopicsAsync(test.CourseId);
        return View(new TestInputModel { Id = test.Id, Title = test.Title, Description = test.Description, TopicId = test.TopicId, PassingPercentage = test.PassingPercentage, TimeLimitMinutes = test.TimeLimitMinutes });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(TestInputModel model)
    {
        var test = await OwnedTestAsync(model.Id);
        if (test is null) return NotFound();
        await ValidateTopicAsync(test.CourseId, model.TopicId);
        if (!ModelState.IsValid) { await LoadTopicsAsync(test.CourseId); return View(model); }
        // Өту балы мен уақыт шегі жаңа attempt-терге ғана әсер етеді (басталғандары snapshot-та сақталған).
        test.Title = model.Title.Trim(); test.Description = Clean(model.Description); test.TopicId = model.TopicId;
        test.PassingPercentage = model.PassingPercentage; test.TimeLimitMinutes = model.TimeLimitMinutes;
        await Db.SaveChangesAsync();
        TempData["Success"] = "Тест параметрлері жаңартылды.";
        return RedirectToAction(nameof(Manage), new { id = test.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Manage(int id)
    {
        var test = await Db.Tests.AsNoTracking().Include(x => x.Course).Include(x => x.Topic)
            .Include(x => x.Questions.OrderBy(q => q.Order)).ThenInclude(x => x.Options.OrderBy(o => o.Order))
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.Id == id && x.Course.TeacherId == UserId);
        if (test is null) return NotFound();
        ViewBag.Attempts = await Db.TestAttempts.CountAsync(x => x.TestId == id);
        return View(test);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddQuestion(int testId, QuestionInputModel model)
    {
        var test = await OwnedTestAsync(testId);
        if (test is null) return NotFound();
        if (test.Status != PublicationStatus.Draft) { TempData["Error"] = "Сұрақ қосу үшін тестті жоба күйіне қайтарыңыз."; return RedirectToAction(nameof(Manage), new { id = testId }); }
        var options = BuildOptions(model);
        if (!ModelState.IsValid) { TempData["Error"] = ModelErrors(); return RedirectToAction(nameof(Manage), new { id = testId }); }
        var order = (await Db.Questions.Where(x => x.TestId == testId).MaxAsync(x => (int?)x.Order) ?? 0) + 1;
        var question = new Question { TestId = testId, Text = model.Text.Trim(), Explanation = Clean(model.Explanation), Points = model.Points, Order = order, Type = model.Type };
        foreach (var option in options) question.Options.Add(option);
        Db.Questions.Add(question);
        await Db.SaveChangesAsync();
        TempData["Success"] = "Сұрақ қосылды.";
        return RedirectToAction(nameof(Manage), new { id = testId });
    }

    [HttpGet]
    public async Task<IActionResult> EditQuestion(int id)
    {
        var q = await OwnedQuestionAsync(id);
        if (q is null) return NotFound();
        if (q.Test.Status != PublicationStatus.Draft) { TempData["Error"] = "Сұрақты өзгерту үшін тестті жоба күйіне қайтарыңыз."; return RedirectToAction(nameof(Manage), new { id = q.TestId }); }
        var ordered = q.Options.OrderBy(x => x.Order).ToList();
        var model = new QuestionInputModel
        {
            Id = q.Id, Text = q.Text, Explanation = q.Explanation, Points = q.Points, Type = q.Type,
            Options = ordered.Select(x => (string?)x.Text).Concat(Enumerable.Repeat<string?>("", Math.Max(0, 4 - ordered.Count))).ToList(),
            CorrectOptionIndex = Math.Max(0, ordered.FindIndex(x => x.IsCorrect)),
            TrueFalseAnswer = q.Type != QuestionType.TrueFalse || ordered.FindIndex(x => x.IsCorrect) == 0
        };
        ViewBag.TestId = q.TestId;
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditQuestion(QuestionInputModel model)
    {
        var q = await OwnedQuestionAsync(model.Id);
        if (q is null) return NotFound();
        if (q.Test.Status != PublicationStatus.Draft) { TempData["Error"] = "Сұрақты өзгерту үшін тестті жоба күйіне қайтарыңыз."; return RedirectToAction(nameof(Manage), new { id = q.TestId }); }
        var options = BuildOptions(model);
        if (!ModelState.IsValid) { ViewBag.TestId = q.TestId; return View(model); }
        q.Text = model.Text.Trim(); q.Explanation = Clean(model.Explanation); q.Points = model.Points; q.Type = model.Type;
        // Жауап нұсқалары қайта құрылады. Бұрынғы attempt нәтижелері AttemptAnswer snapshot-тарында сақталған
        // (SelectedAnswerOptionId FK — SetNull), сондықтан тарих бұзылмайды.
        // Екі SaveChanges бір транзакцияда: сәтсіздік болса, сұрақ нұсқасыз қалмайды.
        await using var transaction = await Db.Database.BeginTransactionAsync();
        Db.AnswerOptions.RemoveRange(q.Options);
        await Db.SaveChangesAsync();
        foreach (var option in options) q.Options.Add(option);
        await Db.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Success"] = "Сұрақ жаңартылды.";
        return RedirectToAction(nameof(Manage), new { id = q.TestId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteQuestion(int id)
    {
        var q = await OwnedQuestionAsync(id);
        if (q is null) return NotFound();
        if (q.Test.Status != PublicationStatus.Draft) TempData["Error"] = "Сұрақты өшіру үшін тестті жоба күйіне қайтарыңыз.";
        else if (await Db.AttemptAnswers.AnyAsync(x => x.QuestionId == id)) TempData["Error"] = "Бұл сұраққа студент жауаптары бар, оны өшіруге болмайды. Мәтінін өзгертіңіз немесе жаңа тест құрыңыз.";
        else
        {
            Db.AnswerOptions.RemoveRange(q.Options);
            Db.Questions.Remove(q);
            await Db.SaveChangesAsync();
            TempData["Success"] = "Сұрақ өшірілді.";
        }
        return RedirectToAction(nameof(Manage), new { id = q.TestId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveQuestion(int id, bool up)
    {
        var q = await OwnedQuestionAsync(id);
        if (q is null) return NotFound();
        var neighbour = up
            ? await Db.Questions.Where(x => x.TestId == q.TestId && x.Order < q.Order).OrderByDescending(x => x.Order).FirstOrDefaultAsync()
            : await Db.Questions.Where(x => x.TestId == q.TestId && x.Order > q.Order).OrderBy(x => x.Order).FirstOrDefaultAsync();
        if (neighbour is not null) await SwapOrderAsync(q, neighbour, x => x.Order, (x, v) => x.Order = v);
        return RedirectToAction(nameof(Manage), new { id = q.TestId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id)
    {
        var test = await Db.Tests.Include(x => x.Questions).ThenInclude(x => x.Options).SingleOrDefaultAsync(x => x.Id == id && x.Course.TeacherId == UserId);
        if (test is null) return NotFound();
        if (test.Questions.Count == 0) TempData["Error"] = "Тестте кемінде бір сұрақ болуы керек.";
        else if (test.Questions.Any(x => x.Options.Count < 2 || x.Options.Count(o => o.IsCorrect) != 1)) TempData["Error"] = "Әр сұрақта кемінде екі нұсқа және дәл бір дұрыс жауап болуы керек.";
        else
        {
            test.Status = PublicationStatus.Published;
            await Db.SaveChangesAsync();
            TempData["Success"] = "Тест жарияланды.";
        }
        return RedirectToAction(nameof(Manage), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unpublish(int id) => await SetStatusAsync(id, PublicationStatus.Draft, "Тест жоба күйіне қайтарылды. Басталған әрекеттер тапсыру кезіндегі нұсқамен аяқталады.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id) => await SetStatusAsync(id, PublicationStatus.Archived, "Тест архивке жіберілді.");

    private async Task<IActionResult> SetStatusAsync(int id, PublicationStatus status, string message)
    {
        var test = await OwnedTestAsync(id);
        if (test is null) return NotFound();
        test.Status = status;
        await Db.SaveChangesAsync();
        TempData["Success"] = message;
        return RedirectToAction(nameof(Manage), new { id });
    }

    private List<AnswerOption> BuildOptions(QuestionInputModel model)
    {
        if (!Enum.IsDefined(model.Type)) { ModelState.AddModelError(nameof(model.Type), "Сұрақ түрі қате."); return []; }
        if (model.Type == QuestionType.TrueFalse)
            return
            [
                new AnswerOption { Text = "Дұрыс", IsCorrect = model.TrueFalseAnswer, Order = 1 },
                new AnswerOption { Text = "Жалған", IsCorrect = !model.TrueFalseAnswer, Order = 2 }
            ];

        // Бос нұсқалар алынып тасталады, бірақ дұрыс жауап индексі бастапқы өріс нөміріне сәйкес болуы керек.
        var filled = model.Options.Select((text, index) => (text: text?.Trim(), index)).Where(x => !string.IsNullOrWhiteSpace(x.text)).ToList();
        if (filled.Count < 2) ModelState.AddModelError(nameof(model.Options), "Кемінде екі жауап нұсқасын толтырыңыз.");
        if (filled.Count > 6) ModelState.AddModelError(nameof(model.Options), "Ең көбі 6 нұсқа.");
        if (filled.Any(x => x.text!.Length > 1500)) ModelState.AddModelError(nameof(model.Options), "Нұсқа 1500 таңбадан аспауы керек.");
        if (!filled.Any(x => x.index == model.CorrectOptionIndex)) ModelState.AddModelError(nameof(model.CorrectOptionIndex), "Дұрыс жауап ретінде толтырылған нұсқаны таңдаңыз.");
        if (filled.Select(x => x.text!.ToLowerInvariant()).Distinct().Count() != filled.Count) ModelState.AddModelError(nameof(model.Options), "Жауап нұсқалары қайталанбауы керек.");
        return filled.Select((x, i) => new AnswerOption { Text = x.text!, IsCorrect = x.index == model.CorrectOptionIndex, Order = i + 1 }).ToList();
    }

    private async Task ValidateTopicAsync(int courseId, int? topicId)
    {
        if (topicId.HasValue && !await Db.Topics.AnyAsync(x => x.Id == topicId && x.CourseId == courseId))
            ModelState.AddModelError("TopicId", "Тақырып бұл курсқа тиесілі емес.");
    }

    private async Task LoadTopicsAsync(int courseId) =>
        ViewBag.Topics = new SelectList(await Db.Topics.AsNoTracking().Where(x => x.CourseId == courseId).OrderBy(x => x.Order).ToListAsync(), "Id", "Title");

    private Task<Test?> OwnedTestAsync(int id) => Db.Tests.SingleOrDefaultAsync(x => x.Id == id && x.Course.TeacherId == UserId);
    private Task<Question?> OwnedQuestionAsync(int id) => Db.Questions.Include(x => x.Test).Include(x => x.Options).SingleOrDefaultAsync(x => x.Id == id && x.Test.Course.TeacherId == UserId);
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
