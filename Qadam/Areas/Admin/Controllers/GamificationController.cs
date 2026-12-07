using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qadam.Data.Identity;
using Qadam.Services.Gamification;

namespace Qadam.Areas.Admin.Controllers;

/// <summary>
/// XP ledger тұтастығы (read-only) және reconciliation. XP-ті қолмен қосу/өзгерту/жою мүмкіндігі жоқ:
/// reconciliation тек сақталған жарамды оқу деректерінен жетіспейтін жазбаларды idempotent түрде қосады.
/// </summary>
[Area("Admin"), Authorize(Roles = Roles.Admin)]
public sealed class GamificationController(IXpReconciliationService reconciliation, ILogger<GamificationController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await reconciliation.GetIntegrityAsync(cancellationToken));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reconcile(CancellationToken cancellationToken)
    {
        var report = await reconciliation.ReconcileAsync(cancellationToken);
        logger.LogInformation("Admin {User} XP reconciliation іске қосты: +{Xp} XP.", User.Identity?.Name, report.XpAdded);
        TempData["Success"] = report.TotalMissing == 0 && report.AchievementsAwarded == 0
            ? "Reconciliation аяқталды: жетіспейтін жазба жоқ (ledger толық)."
            : $"Reconciliation аяқталды: {report.TotalMissing} жазба қосылды (+{report.XpAdded} XP), {report.AchievementsAwarded} жетістік ашылды.";
        return RedirectToAction(nameof(Index));
    }
}
