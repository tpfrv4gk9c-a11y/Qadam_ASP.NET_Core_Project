using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Services.AI.Usage;
using Qadam.Services.Common;
using Qadam.Services.Gamification;
using Qadam.Services.Implementations;
using Qadam.Services.Interfaces;
using Qadam.ViewModels.Tests;

namespace Qadam.Areas.Student.Controllers;

/// <summary>Attempt тек иесіне (StudentId == userId) көрінеді; сұрақтар attempt snapshot-ынан көрсетіледі, дұрыс жауаптар клиентке жіберілмейді.</summary>
[Area("Student"), Authorize(Roles = "Student")]
public sealed class TestsController(ApplicationDbContext db, ITestService tests, AiAvailability ai) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int id)
    {
        try
        {
            var attempt = await tests.StartAsync(id, UserId);
            return RedirectToAction(nameof(Take), new { id = attempt.PublicId });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule())
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(History));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Take(Guid id)
    {
        var attempt = await db.TestAttempts.AsNoTracking().Include(x => x.Test)
            .SingleOrDefaultAsync(x => x.PublicId == id && x.StudentId == UserId);
        if (attempt is null) return NotFound();
        if (attempt.IsCompleted) return RedirectToAction(nameof(Result), new { id });
        var expired = DateTime.UtcNow > attempt.ExpiresAt + TestService.SubmitGracePeriod;
        var questions = AttemptSnapshotSerializer.Deserialize(attempt.QuestionsSnapshotJson);
        return View(new TestTakeViewModel
        {
            AttemptId = attempt.PublicId,
            ServerNow = DateTime.UtcNow,
            TestId = attempt.TestId,
            CourseId = attempt.Test.CourseId,
            Title = attempt.TestTitleSnapshot,
            ExpiresAt = attempt.ExpiresAt,
            IsExpired = expired || questions.Count == 0,
            PassingPercentage = attempt.PassingPercentageSnapshot,
            Questions = questions.OrderBy(x => x.Order).Select(q => new TestQuestionViewModel
            {
                Id = q.QuestionId, Text = q.Text, Points = q.Points, Type = q.Type,
                Options = q.Options.OrderBy(o => o.Order).Select(o => new TestOptionViewModel { Id = o.OptionId, Text = o.Text }).ToList()
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(Guid attemptId, Dictionary<int, int?> answers)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Жауаптар форматы қате.";
            return RedirectToAction(nameof(Take), new { id = attemptId });
        }
        try
        {
            var result = await tests.SubmitAsync(attemptId, UserId, answers);
            return RedirectToAction(nameof(Result), new { id = result.PublicId });
        }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule())
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Take), new { id = attemptId });
        }
    }

    public async Task<IActionResult> Result(Guid id)
    {
        var attempt = await db.TestAttempts.AsNoTracking().Include(x => x.Test).Include(x => x.Answers)
            .SingleOrDefaultAsync(x => x.PublicId == id && x.StudentId == UserId && x.IsCompleted);
        if (attempt is null) return NotFound();
        var order = AttemptSnapshotSerializer.Deserialize(attempt.QuestionsSnapshotJson).ToDictionary(x => x.QuestionId, x => x.Order);
        attempt.Answers = attempt.Answers.OrderBy(x => order.GetValueOrDefault(x.QuestionId, int.MaxValue)).ThenBy(x => x.Id).ToList();

        // XP: тесттен алғаш өткен attempt қана XP алады (ledger-дегі нақты жазба). Қайталама өту — жалған XP көрсетілмейді.
        int? earnedXp = null;
        if (attempt.Passed)
        {
            var firstPassId = await db.TestAttempts.AsNoTracking()
                .Where(x => x.StudentId == UserId && x.TestId == attempt.TestId && x.IsCompleted && x.Passed)
                .OrderBy(x => x.SubmittedAt).ThenBy(x => x.Id).Select(x => x.Id).FirstOrDefaultAsync();
            if (firstPassId == attempt.Id)
            {
                var sourceId = attempt.TestId.ToString();
                earnedXp = await db.XpEvents.AsNoTracking()
                    .Where(x => x.UserId == UserId && x.RuleCode == XpRuleCodes.TestFirstPass && x.SourceId == sourceId)
                    .Select(x => (int?)x.Points).FirstOrDefaultAsync();
            }
        }
        ViewData["EarnedXp"] = earnedXp;
        ViewData["AiAvailable"] = ai.IsAvailable;
        return View(attempt);
    }

    public async Task<IActionResult> History()
    {
        return View(await db.TestAttempts.AsNoTracking().Where(x => x.StudentId == UserId && x.IsCompleted)
            .Include(x => x.Test).ThenInclude(x => x.Course)
            .OrderByDescending(x => x.SubmittedAt).ToListAsync());
    }
}
