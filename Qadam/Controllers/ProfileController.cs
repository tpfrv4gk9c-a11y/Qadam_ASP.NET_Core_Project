using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Identity;
using Qadam.Services.Gamification;
using Qadam.ViewModels.Account;

namespace Qadam.Controllers;

/// <summary>Профиль тек ағымдағы пайдаланушыға тиесілі: id параметрі қабылданбайды (IDOR мүмкін емес).</summary>
[Authorize]
public sealed class ProfileController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, ApplicationDbContext db, IGamificationService gamification) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        return View(await BuildAsync(user, null));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileViewModel model)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        ModelState.Remove(nameof(model.Email)); ModelState.Remove(nameof(model.Role));
        if (!ModelState.IsValid) return View(await BuildAsync(user, model));

        user.FullName = model.FullName.Trim();
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(await BuildAsync(user, model));
        }
        var profile = await db.UserProfiles.SingleOrDefaultAsync(x => x.UserId == user.Id);
        if (profile is null) { profile = new UserProfile { UserId = user.Id }; db.UserProfiles.Add(profile); }
        profile.Biography = string.IsNullOrWhiteSpace(model.Biography) ? null : model.Biography.Trim();
        await db.SaveChangesAsync();
        await signIn.RefreshSignInAsync(user);
        TempData["Success"] = "Профиль жаңартылды.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet] public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await users.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }
        // ChangePasswordAsync security stamp-ты жаңартады: басқа құрылғылардағы сессиялар жабылады, ағымдағысы жаңартылады.
        await signIn.RefreshSignInAsync(user);
        TempData["Success"] = "Құпиясөз өзгертілді. Басқа құрылғылардағы сессиялар жабылады.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<ProfileViewModel> BuildAsync(ApplicationUser user, ProfileViewModel? posted)
    {
        var profile = await db.UserProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == user.Id);
        var roles = await users.GetRolesAsync(user);
        return new ProfileViewModel
        {
            FullName = posted?.FullName ?? user.FullName,
            Biography = posted is null ? profile?.Biography : posted.Biography,
            Email = user.Email ?? string.Empty,
            Role = string.Join(", ", roles.Select(r => r switch { "Admin" => "Әкімші", "Teacher" => "Оқытушы", "Student" => "Студент", _ => r })),
            CreatedAt = user.CreatedAt,
            Gamification = roles.Contains(Roles.Student) ? await gamification.GetSummaryAsync(user.Id) : null,
            LeaderboardAlias = profile?.LeaderboardAlias
        };
    }
}
