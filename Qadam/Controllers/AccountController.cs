using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Identity;
using Qadam.ViewModels.Account;

namespace Qadam.Controllers;

public sealed class AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, ApplicationDbContext db, ILogger<AccountController> logger) : Controller
{
    [AllowAnonymous, HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    /// <summary>Public registration тек Student рөлін береді: рөл форма арқылы қабылданбайды (privilege escalation жоқ).</summary>
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var email = model.Email.Trim();
        var user = new ApplicationUser { UserName = email, Email = email, FullName = model.FullName.Trim(), CreatedAt = DateTime.UtcNow };
        var created = await users.CreateAsync(user, model.Password);
        if (!created.Succeeded)
        {
            AddErrors(created);
            await transaction.RollbackAsync();
            return View(model);
        }
        var roleResult = await users.AddToRoleAsync(user, Roles.Student);
        if (!roleResult.Succeeded)
        {
            AddErrors(roleResult);
            await transaction.RollbackAsync();
            return View(model);
        }
        db.UserProfiles.Add(new UserProfile { UserId = user.Id });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        await signIn.SignInAsync(user, isPersistent: false);
        logger.LogInformation("Жаңа Student тіркелді: {UserId}", user.Id);
        TempData["Success"] = "Аккаунтыңыз сәтті құрылды.";
        return RedirectToAction("Index", "Dashboard", new { area = Roles.Student });
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null) =>
        User.Identity?.IsAuthenticated == true ? RedirectToDashboard() : View(new LoginViewModel { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await users.FindByEmailAsync(model.Email.Trim());
        // Email бар-жоғы ашылмауы үшін барлық сәтсіз жағдайда бірдей хабар көрсетіледі.
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Email немесе құпиясөз қате.");
            return View(model);
        }
        var result = await signIn.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl)) return LocalRedirect(model.ReturnUrl);
            return await RedirectToDashboardAsync(user);
        }
        if (result.IsLockedOut) logger.LogWarning("Аккаунт уақытша бұғатталды: {UserId}", user.Id);
        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "Сәтсіз әрекеттер көп болғандықтан аккаунт уақытша бұғатталды. Кейінірек қайталаңыз."
            : "Email немесе құпиясөз қате.");
        return View(model);
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Index", "Home", new { area = "" });
    }

    [AllowAnonymous, HttpGet]
    public IActionResult AccessDenied() => View();

    private IActionResult RedirectToDashboard()
    {
        var area = User.IsInRole(Roles.Admin) ? Roles.Admin : User.IsInRole(Roles.Teacher) ? Roles.Teacher : Roles.Student;
        return RedirectToAction("Index", "Dashboard", new { area });
    }

    private async Task<IActionResult> RedirectToDashboardAsync(ApplicationUser user)
    {
        var roles = await users.GetRolesAsync(user);
        var area = roles.Contains(Roles.Admin) ? Roles.Admin : roles.Contains(Roles.Teacher) ? Roles.Teacher : Roles.Student;
        return RedirectToAction("Index", "Dashboard", new { area });
    }

    private void AddErrors(IdentityResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
    }
}
