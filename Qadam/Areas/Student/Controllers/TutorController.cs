using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Qadam.Services.AI;
using Qadam.Services.AI.Tutor;
using Qadam.Services.AI.Usage;
using Qadam.Services.Common;
using Qadam.ViewModels.AI;

namespace Qadam.Areas.Student.Controllers;

/// <summary>AI Tutor. Сұхбат id тек иесі үшін (бөтен → 404). Хабарлама рөлі мен system prompt клиенттен қабылданбайды.</summary>
[Area("Student"), Authorize(Roles = "Student")]
public sealed class TutorController(IAiTutorService tutor, IAiConsentService consent, AiAvailability availability, IAiUsageService usage) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index(int? id)
    {
        var conversation = id is { } c ? await tutor.GetAsync(UserId, c) : null;
        if (id is not null && conversation is null) return NotFound();
        return View(new TutorPageViewModel(await tutor.ListAsync(UserId), conversation, await consent.HasConsentAsync(UserId),
            availability.IsAvailable, availability.UnavailableReason, await usage.GetQuotaAsync(UserId), await tutor.HasActiveTestAsync(UserId),
            availability.Options.TutorMaxMessageCharacters));
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("ai")]
    public async Task<IActionResult> Send(int? conversationId, string? message)
    {
        try
        {
            var result = await tutor.SendAsync(UserId, conversationId, message ?? string.Empty, HttpContext.RequestAborted);
            if (result is null) return NotFound();
            if (result.Error is not null) TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { id = result.ConversationId });
        }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule())
        {
            TempData["Error"] = ex.Message;
            TempData["Draft"] = message is { Length: <= 8000 } ? message : null; // енгізілген мәтін жоғалмайды
            return RedirectToAction(nameof(Index), new { id = conversationId });
        }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("ai")]
    public async Task<IActionResult> Retry(int id)
    {
        try
        {
            var result = await tutor.RetryAsync(UserId, id, HttpContext.RequestAborted);
            if (result is null) return NotFound();
            if (result.Error is not null) TempData["Error"] = result.Error;
        }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule()) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> New()
    {
        try { return RedirectToAction(nameof(Index), new { id = await tutor.CreateAsync(UserId) }); }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule())
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Rename(int id, string? title)
    {
        try
        {
            if (!await tutor.RenameAsync(UserId, id, title ?? string.Empty)) return NotFound();
            TempData["Success"] = "Атауы өзгертілді.";
        }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule()) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await tutor.DeleteAsync(UserId, id)) return NotFound();
        TempData["Success"] = "Сұхбат толық өшірілді.";
        return RedirectToAction(nameof(Index));
    }
}
