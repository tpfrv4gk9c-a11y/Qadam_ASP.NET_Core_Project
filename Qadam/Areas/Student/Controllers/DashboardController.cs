using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Services.Interfaces;
using Qadam.ViewModels.Student;

namespace Qadam.Areas.Student.Controllers;

/// <summary>Барлық көрсеткіштер тек ағымдағы студенттің деректерінен (StudentId == userId) есептеледі.</summary>
[Area("Student"), Authorize(Roles = "Student")]
public sealed class DashboardController(ApplicationDbContext db, IProgressService progress) : Controller
{
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var enrollments = await db.Enrollments.AsNoTracking()
            .Where(x => x.StudentId == userId && x.Course.Status == PublicationStatus.Published)
            .OrderByDescending(x => x.EnrolledAt)
            .Select(x => new { x.CourseId, x.Course.Title, x.Course.Slug, x.EnrolledAt })
            .ToListAsync();
        var progressMap = await progress.GetCoursesProgressAsync(enrollments.Select(x => x.CourseId).ToList(), userId);
        var courseIds = enrollments.Select(x => x.CourseId).ToList();

        var submittedAssignmentIds = db.Submissions.Where(s => s.StudentId == userId).Select(s => s.AssignmentId);
        var pending = await db.Assignments.AsNoTracking()
            .Where(x => courseIds.Contains(x.CourseId) && x.Status == AssignmentStatus.Published && !submittedAssignmentIds.Contains(x.Id))
            .OrderBy(x => x.DueDate == null).ThenBy(x => x.DueDate)
            .Select(x => new PendingAssignment(x.Id, x.Title, x.Course.Title, x.DueDate))
            .Take(6).ToListAsync();

        var completedAttempts = db.TestAttempts.Where(x => x.StudentId == userId && x.IsCompleted);
        return View(new StudentDashboardViewModel
        {
            Courses = enrollments.Select(x => new StudentCourseProgress(x.CourseId, x.Title, x.Slug, progressMap[x.CourseId], x.EnrolledAt)).ToList(),
            RecentAttempts = await completedAttempts.AsNoTracking().OrderByDescending(x => x.SubmittedAt).Take(5).ToListAsync(),
            RecentSubmissions = await db.Submissions.AsNoTracking().Where(x => x.StudentId == userId).Include(x => x.Assignment)
                .OrderByDescending(x => x.SubmittedAt).Take(5).ToListAsync(),
            PendingAssignments = pending,
            RecentEvents = await db.AnalyticsEvents.AsNoTracking().Where(x => x.UserId == userId).OrderByDescending(x => x.OccurredAt).Take(8).ToListAsync(),
            CompletedAttempts = await completedAttempts.CountAsync(),
            PassedAttempts = await completedAttempts.CountAsync(x => x.Passed),
            CompletedResources = await db.ResourceProgress.CountAsync(x => x.StudentId == userId)
        });
    }
}
