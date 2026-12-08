using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Identity;
using Qadam.Services.Common;
using Qadam.Services.Interfaces;
using Qadam.ViewModels.Admin;

namespace Qadam.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public sealed class UsersController(UserManager<ApplicationUser> users, ApplicationDbContext db, IAnalyticsService analytics, ILogger<UsersController> logger) : Controller
{
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public const int PageSize = 25;

    public async Task<IActionResult> Index(string? search, string? role, int page = 1)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.FullName.Contains(term) || (x.Email != null && x.Email.Contains(term)));
        }
        if (!string.IsNullOrWhiteSpace(role) && Roles.All.Contains(role))
        {
            var userIds = db.UserRoles.Where(x => x.RoleId == db.Roles.Where(r => r.Name == role).Select(r => r.Id).FirstOrDefault()).Select(x => x.UserId);
            query = query.Where(x => userIds.Contains(x.Id));
        }
        var total = await query.CountAsync();
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, pageCount);
        var list = await query.OrderBy(x => x.FullName).ThenBy(x => x.Id).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();
        var ids = list.Select(x => x.Id).ToList();
        var roleMap = (await db.UserRoles.Where(ur => ids.Contains(ur.UserId)).Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name }).ToListAsync())
            .GroupBy(x => x.UserId).ToDictionary(x => x.Key, x => string.Join(", ", x.Select(y => y.Name)));
        var now = DateTimeOffset.UtcNow;
        ViewBag.RoleFilter = role; ViewBag.Search = search; ViewBag.Page = page; ViewBag.PageCount = pageCount; ViewBag.Total = total;
        return View(list.Select(u => new AdminUserRow(u.Id, u.FullName, u.Email ?? string.Empty, roleMap.GetValueOrDefault(u.Id, "—"), u.IsActive,
            u.LockoutEnd.HasValue && u.LockoutEnd > now, u.CreatedAt)).ToList());
    }

    [HttpGet] public IActionResult CreateTeacher() => View(new CreateTeacherViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTeacher(CreateTeacherViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        await using var tx = await db.Database.BeginTransactionAsync();
        var email = model.Email.Trim();
        var user = new ApplicationUser { UserName = email, Email = email, FullName = model.FullName.Trim(), EmailConfirmed = true, CreatedAt = DateTime.UtcNow };
        var result = await users.CreateAsync(user, model.Password);
        if (result.Succeeded) result = await users.AddToRoleAsync(user, Roles.Teacher);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            await tx.RollbackAsync();
            return View(model);
        }
        db.UserProfiles.Add(new UserProfile { UserId = user.Id });
        await analytics.StageAsync(AnalyticsEventKeys.Audit("teacher-created"), CurrentUserId, AnalyticsEventTypes.TeacherCreated, "User", user.Id, new { email });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        logger.LogInformation("Admin {AdminId} Teacher аккаунтын құрды: {UserId}", CurrentUserId, user.Id);
        TempData["Success"] = $"Teacher аккаунты құрылды: {email}. Бастапқы құпиясөзді оқытушыға қауіпсіз арнамен беріңіз.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Пайдаланушыны бұғаттау/ашу. Security stamp жаңартылады — белсенді сессиялар келесі тексеруде жабылады.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLock(string id, bool locked)
    {
        if (id == CurrentUserId) { TempData["Error"] = "Өз аккаунтыңызды бұғаттай алмайсыз."; return RedirectToAction(nameof(Index)); }
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        user.IsActive = !locked;
        var result = await users.UpdateAsync(user);
        if (result.Succeeded) result = await users.SetLockoutEnabledAsync(user, true);
        if (result.Succeeded) result = await users.SetLockoutEndDateAsync(user, locked ? DateTimeOffset.MaxValue : null);
        if (result.Succeeded && !locked) result = await users.ResetAccessFailedCountAsync(user);
        if (result.Succeeded) result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(" ", result.Errors.Select(x => x.Description));
            return RedirectToAction(nameof(Index));
        }
        await analytics.RecordAsync(AnalyticsEventKeys.Audit(locked ? "user-locked" : "user-unlocked"), CurrentUserId,
            locked ? AnalyticsEventTypes.UserLocked : AnalyticsEventTypes.UserUnlocked, "User", id);
        logger.LogWarning("Admin {AdminId} пайдаланушы {UserId} күйін өзгертті: locked={Locked}", CurrentUserId, id, locked);
        TempData["Success"] = locked ? $"{user.Email} бұғатталды, белсенді сессиялары жабылады." : $"{user.Email} бұғаттан шығарылды.";
        return RedirectToAction(nameof(Index));
    }
}
