using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Learning;

namespace Qadam.Areas.Teacher.Controllers;

/// <summary>
/// Teacher контроллерлерінің ортақ негізі. Барлық әрекет ресурс иесін (Course.TeacherId == ағымдағы пайдаланушы) тексереді:
/// басқа оқытушының курсы 404 қайтарады (бар-жоғы ашылмайды).
/// </summary>
[Area("Teacher"), Authorize(Roles = "Teacher")]
public abstract class TeacherControllerBase(ApplicationDbContext db) : Controller
{
    protected ApplicationDbContext Db { get; } = db;
    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    protected Task<bool> OwnsCourseAsync(int courseId) => Db.Courses.AnyAsync(x => x.Id == courseId && x.TeacherId == UserId);
    protected Task<Course?> OwnedCourseAsync(int courseId) => Db.Courses.SingleOrDefaultAsync(x => x.Id == courseId && x.TeacherId == UserId);

    protected string ModelErrors() => string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());

    /// <summary>
    /// Екі элементтің Order мәнін ауыстырады. (ParentId, Order) unique index бұзылмауы үшін уақытша теріс мән қолданылады.
    /// </summary>
    protected async Task SwapOrderAsync<T>(T first, T second, Func<T, int> get, Action<T, int> set) where T : class
    {
        await using var transaction = await Db.Database.BeginTransactionAsync();
        var a = get(first); var b = get(second);
        set(first, -a - 100000);
        await Db.SaveChangesAsync();
        set(second, a);
        await Db.SaveChangesAsync();
        set(first, b);
        await Db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
