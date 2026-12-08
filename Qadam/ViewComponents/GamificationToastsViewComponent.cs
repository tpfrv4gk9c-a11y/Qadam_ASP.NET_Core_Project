using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Qadam.Data.Identity;
using Qadam.Services.Gamification;
using Qadam.ViewModels.Student;

namespace Qadam.ViewComponents;

/// <summary>
/// Студентке жаңа жетістік пен жаңа деңгей туралы бір реттік хабарлама. "Көрілді" белгісі шартты UPDATE арқылы
/// қойылады, сондықтан бетті жаңарту немесе екінші қойынды хабарламаны қайталамайды. Қате болса — хабарлама жай көрсетілмейді.
/// </summary>
public sealed class GamificationToastsViewComponent(IAchievementService achievements, IGamificationService gamification, ILogger<GamificationToastsViewComponent> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var principal = UserClaimsPrincipal;
        if (principal.Identity?.IsAuthenticated != true || !principal.IsInRole(Roles.Student)) return Content(string.Empty);
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return Content(string.Empty);

        var toasts = new List<ToastItem>();
        // Нақты серверлік XP марапаты болса ғана (LearningController.Complete ledger-ден оқиды).
        if (TempData["XpToast"] is int xp && xp > 0)
            toasts.Add(new ToastItem("xp", $"+{xp} XP", "Материалды аяқтағаныңыз үшін.", "bolt"));
        try
        {
            var level = await gamification.GetLevelAsync(userId, HttpContext.RequestAborted);
            if (level.Level > 1 && await gamification.TryAcknowledgeLevelAsync(userId, level.Level, HttpContext.RequestAborted))
                toasts.Add(new ToastItem("level", $"Жаңа деңгей: {level.Level}", $"Барлығы {level.TotalXp} XP. Жарайсыз!", "arrow-up"));
            foreach (var a in await achievements.TakeUnseenAsync(userId, HttpContext.RequestAborted))
                toasts.Add(new ToastItem("achievement", $"Жаңа жетістік: {a.Name}", a.Description, a.IconKey));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Gamification хабарламалары жүктелмеді.");
        }
        return toasts.Count == 0 ? Content(string.Empty) : View(toasts);
    }
}
