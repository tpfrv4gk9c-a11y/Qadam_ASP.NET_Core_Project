using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Qadam.Services.AI;
using Qadam.Services.AI.ErrorAnalysis;
using Qadam.Services.AI.Recommendations;
using Qadam.Services.AI.StudyPlans;
using Qadam.Services.AI.Usage;
using Qadam.Services.Common;
using Qadam.ViewModels.AI;

namespace Qadam.Areas.Student.Controllers;

/// <summary>
/// Student AI беттері. Барлық логика сервистерде; userId тек claim-нен; бөтен attempt/ұсыныс → 404.
/// AI шақыратын POST-тар "ai" rate limit саясатымен; квота мен келісім сервисте тексеріледі.
/// </summary>
[Area("Student"), Authorize(Roles = "Student")]
public sealed class AiController(IAiConsentService consent, AiAvailability availability, IAiUsageService usage, IAiErrorAnalysisService analyses,
    IAiRecommendationService recommendations, IAiStudyPlanService plans) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index() => View(new AiHubViewModel(
        await consent.HasConsentAsync(UserId), availability.IsAvailable, availability.UnavailableReason, availability.Provider, availability.Model,
        await usage.GetQuotaAsync(UserId), availability.Options.ConsentVersion));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Consent(bool grant, string? returnUrl)
    {
        if (grant) await consent.GrantAsync(UserId); else await consent.RevokeAsync(UserId);
        TempData["Success"] = grant ? "Келісім сақталды. AI функцияларын пайдалана аласыз." : "Келісім қайтарылды. AI-ға ешқандай дерек жіберілмейді.";
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Analysis(Guid id)
    {
        var page = await analyses.GetPageAsync(UserId, id);
        return page is null ? NotFound() : View(page);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("ai")]
    public async Task<IActionResult> Analyze(Guid id, bool reanalyze = false)
    {
        try
        {
            var result = await analyses.AnalyzeAsync(UserId, id, reanalyze, HttpContext.RequestAborted);
            if (result is null) return NotFound();
            switch (result.Outcome)
            {
                case AnalysisOutcome.Completed: TempData["Success"] = "AI талдауы дайын."; break;
                case AnalysisOutcome.Cached: TempData["Success"] = "Бұрынғы AI талдауы көрсетілді (жаңа сұраныс жіберілген жоқ)."; break;
                case AnalysisOutcome.Failed: TempData["Error"] = result.Message; break;
                default: TempData["Success"] = result.Message; break;
            }
        }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule()) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Analysis), new { id });
    }

    public async Task<IActionResult> Recommendations() => View(await recommendations.GetPageAsync(UserId));

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("ai")]
    public async Task<IActionResult> GenerateRecommendations(string? returnUrl)
    {
        try
        {
            var result = await recommendations.GenerateAsync(UserId, HttpContext.RequestAborted);
            if (result.Outcome == RecommendationOutcome.Generated) TempData["Success"] = $"AI {result.Count} материал ұсынды.";
            else if (result.Outcome == RecommendationOutcome.Failed) TempData["Error"] = result.Message + " Төменде жүйелік ұсыныстар көрсетілген.";
            else TempData["Success"] = result.Message;
        }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule()) { TempData["Error"] = ex.Message; }
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Recommendations));
    }

    /// <summary>Ұсынысты ашу: «ашылды» белгісі + серверде құрылған сабақ сілтемесіне redirect. XP берілмейді.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenRecommendation(int id)
    {
        var resourceId = await recommendations.OpenAsync(UserId, id);
        if (resourceId is null)
        {
            TempData["Error"] = "Бұл ұсыныс енді қолжетімсіз.";
            return RedirectToAction(nameof(Recommendations));
        }
        return RedirectToAction("Resource", "Learning", new { area = "Student", id = resourceId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DismissRecommendation(int id, string? returnUrl)
    {
        if (!await recommendations.DismissAsync(UserId, id)) return NotFound();
        TempData["Success"] = "Ұсыныс жабылды.";
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Recommendations));
    }

    public async Task<IActionResult> StudyPlan(int? courseId)
    {
        var courses = await plans.EnrolledCoursesAsync(UserId);
        var selected = courseId is { } c && courses.Any(x => x.CourseId == c) ? c : courses.FirstOrDefault().CourseId;
        return View(new StudyPlanPageViewModel(courses, selected == 0 ? null : selected,
            selected == 0 ? null : await plans.GetActiveAsync(UserId, selected), plans.AllowedMinutes,
            await consent.HasConsentAsync(UserId), availability.IsAvailable, availability.UnavailableReason));
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("ai")]
    public async Task<IActionResult> CreateStudyPlan(int courseId, int minutesPerDay)
    {
        try
        {
            var (planId, error) = await plans.CreateAsync(UserId, courseId, minutesPerDay, HttpContext.RequestAborted);
            if (planId is null && error is null) return NotFound();
            if (error is not null) TempData["Error"] = error; else TempData["Success"] = "7 күндік оқу жоспары дайын.";
        }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule()) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(StudyPlan), new { courseId });
    }
}
