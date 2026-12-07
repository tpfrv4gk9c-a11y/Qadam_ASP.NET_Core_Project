using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Services.Analytics;
using Qadam.ViewModels.Teacher;

namespace Qadam.Areas.Teacher.Controllers;

/// <summary>Оқытушының жиынтық есебі: тек өз курстарының деректері.</summary>
public sealed class DashboardController(ApplicationDbContext db, ITeacherReportService reports, ITeacherDifficultyService difficulties) : TeacherControllerBase(db)
{
    public async Task<IActionResult> Index()
    {
        var courses = await Db.Courses.AsNoTracking().Where(x => x.TeacherId == UserId)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new TeacherCourseRow(x.Id, x.Title, x.Slug, x.Category.Name, x.Status, x.Enrollments.Count,
                x.Topics.SelectMany(t => t.Resources).Count(r => r.Status == PublicationStatus.Published), x.Tests.Count, x.Assignments.Count))
            .ToListAsync();
        var pendingQuery = Db.Submissions.AsNoTracking()
            .Where(x => x.Assignment.Course.TeacherId == UserId && (x.Status == SubmissionStatus.Submitted || x.Status == SubmissionStatus.UnderReview));
        var attempts = Db.TestAttempts.AsNoTracking().Where(x => x.Test.Course.TeacherId == UserId && x.IsCompleted);
        // SQLite decimal агрегатын қолдамайды, сондықтан пайыздар жадта орташаланады.
        var percentages = await attempts.Select(x => x.Percentage).ToListAsync();
        return View(new TeacherDashboardViewModel
        {
            Analytics = courses.Count == 0 ? null : await reports.GetSummaryAsync(UserId, new ReportFilter()),
            Difficulties = courses.Count == 0 ? null : await difficulties.GetAsync(UserId),
            Courses = courses,
            Students = await Db.Enrollments.Where(x => x.Course.TeacherId == UserId).Select(x => x.StudentId).Distinct().CountAsync(),
            PendingCount = await pendingQuery.CountAsync(),
            Pending = await pendingQuery.OrderBy(x => x.SubmittedAt).Take(10)
                .Select(x => new PendingSubmissionRow(x.Id, x.AssignmentId, x.Assignment.Title, x.Assignment.Course.Title, x.Student.FullName, x.Revision, x.SubmittedAt))
                .ToListAsync(),
            RecentAttempts = await attempts.Include(x => x.Test).Include(x => x.Student).OrderByDescending(x => x.SubmittedAt).Take(10).ToListAsync(),
            RecentGraded = await Db.Submissions.AsNoTracking().Where(x => x.Assignment.Course.TeacherId == UserId && x.GradedAt != null)
                .Include(x => x.Assignment).Include(x => x.Student).OrderByDescending(x => x.GradedAt).Take(8).ToListAsync(),
            AverageTestPercent = percentages.Count > 0 ? Math.Round(percentages.Average(), 1) : null
        });
    }
}
