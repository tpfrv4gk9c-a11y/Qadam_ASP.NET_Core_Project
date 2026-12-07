using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qadam.Services.Gamification;
using Qadam.ViewModels.Student;

namespace Qadam.Areas.Student.Controllers;

/// <summary>
/// Студенттің жетістіктері, XP тарихы және рейтингі. Барлық дерек тек ағымдағы пайдаланушыға (claim) тиесілі:
/// userId, XP, деңгей сияқты мәндер клиенттен қабылданбайды (IDOR/overposting жоқ).
/// </summary>
[Area("Student"), Authorize(Roles = "Student")]
public sealed class GamificationController(
    IGamificationService gamification,
    IAchievementService achievements,
    ILeaderboardService leaderboard) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Achievements(CancellationToken cancellationToken)
    {
        // Жетістіктер туынды күй: бетті ашқанда да idempotent түрде тексеріледі (өткізіп алынған марапат өзін-өзі түзейді).
        await GamificationHooks.EvaluateQuietlyAsync(achievements, UserId, cancellationToken);
        return View(new AchievementsViewModel
        {
            Level = await gamification.GetLevelAsync(UserId, cancellationToken),
            Statuses = await achievements.GetStatusesAsync(UserId, cancellationToken)
        });
    }

    [HttpGet]
    public async Task<IActionResult> History(string? type, string? from, string? to, int page = 1, CancellationToken cancellationToken = default)
    {
        string? error = null;
        var fromDate = ParseDate(from, ref error);
        var toDate = ParseDate(to, ref error);
        if (fromDate is not null && toDate is not null && fromDate > toDate)
        {
            error = "Басталу күні аяқталу күнінен кейін тұр — күн сүзгісі еленбеді.";
            fromDate = toDate = null;
        }
        var filter = new XpHistoryFilter(type, fromDate, toDate, page < 1 ? 1 : page);
        return View(new XpHistoryViewModel
        {
            Level = await gamification.GetLevelAsync(UserId, cancellationToken),
            History = await gamification.GetHistoryAsync(UserId, filter, cancellationToken),
            Error = error
        });
    }

    [HttpGet]
    public async Task<IActionResult> Leaderboard(string? scope, int? courseId, int page = 1, CancellationToken cancellationToken = default)
    {
        var parsed = scope?.ToLowerInvariant() switch
        {
            "week" => LeaderboardScope.Week,
            "course" => LeaderboardScope.Course,
            _ => LeaderboardScope.AllTime
        };
        return View(new LeaderboardViewModel
        {
            Result = await leaderboard.GetAsync(parsed, courseId, page < 1 ? 1 : page, UserId, cancellationToken)
        });
    }

    /// <summary>Leaderboard-қа қатысу баптауы. Тек opt-in/alias қабылданады; басқа өрістер байланыстырылмайды.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LeaderboardPreference([FromForm] bool optIn, [FromForm] string? alias, [FromForm] string? returnTo, CancellationToken cancellationToken)
    {
        await gamification.SetLeaderboardPreferenceAsync(UserId, optIn, alias, cancellationToken);
        TempData["Success"] = optIn ? "Сіз рейтингке қосылдыңыз." : "Сіз рейтингтен шықтыңыз. Атыңыз басқаларға көрсетілмейді.";
        return returnTo == "profile" ? RedirectToAction("Index", "Profile", new { area = "" }) : RedirectToAction(nameof(Leaderboard));
    }

    private static DateOnly? ParseDate(string? value, ref string? error)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", out var date) && date.Year is >= 2000 and <= 2100) return date;
        error = "Күн форматы қате (YYYY-MM-DD) — сүзгі еленбеді.";
        return null;
    }
}
