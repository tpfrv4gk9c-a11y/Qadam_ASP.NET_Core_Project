using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Qadam.Data.Identity;
using Qadam.Models.Common;
using Qadam.Services.AI.Usage;
using Qadam.Services.Common;

namespace Qadam.Areas.Admin.Controllers;

/// <summary>
/// AI мониторингі (read-only агрегат). Студенттердің чат/талдау мазмұны, промпттар және API кілті көрсетілмейді.
/// Provider тексерісі тек осы батырмамен — бет ашылғанда AI шақырылмайды.
/// </summary>
[Area("Admin"), Authorize(Roles = Roles.Admin)]
public sealed class AiController(IAiAdminService admin, ILogger<AiController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await admin.GetSummaryAsync(cancellationToken));

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("ai")]
    public async Task<IActionResult> Check(CancellationToken cancellationToken)
    {
        try
        {
            var result = await admin.CheckProviderAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, cancellationToken);
            logger.LogInformation("Admin {User} AI provider тексерісін іске қосты: {Ok} {Category}.", User.Identity?.Name, result.Ok, result.Category);
            if (result.Ok) TempData["Success"] = $"Provider жауап берді ({result.LatencyMs} мс, модель: {result.Model}).";
            else TempData["Error"] = $"Provider тексерісі сәтсіз: {result.Category.ToDisplay()}.";
        }
        catch (InvalidOperationException ex) when (ex.IsBusinessRule()) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }
}
