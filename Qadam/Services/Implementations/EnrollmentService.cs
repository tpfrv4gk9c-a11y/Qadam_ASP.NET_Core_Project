using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Services.Common;
using Qadam.Services.Interfaces;

namespace Qadam.Services.Implementations;

public sealed class EnrollmentService(ApplicationDbContext db, IAnalyticsService analytics) : IEnrollmentService
{
    public async Task<bool> EnrollAsync(int courseId, string studentId, CancellationToken cancellationToken = default)
    {
        if (!await db.Courses.AnyAsync(x => x.Id == courseId && x.Status == PublicationStatus.Published, cancellationToken))
            throw BusinessRule.Violation("Курс табылмады немесе жарияланбаған.");
        if (await db.Enrollments.AnyAsync(x => x.CourseId == courseId && x.StudentId == studentId, cancellationToken)) return false;

        var enrollment = new Enrollment { CourseId = courseId, StudentId = studentId, EnrolledAt = DateTime.UtcNow };
        db.Enrollments.Add(enrollment);
        await analytics.StageAsync(AnalyticsEventKeys.CourseEnrolled(studentId, courseId), studentId, AnalyticsEventTypes.CourseEnrolled, "Course", courseId.ToString(), cancellationToken: cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Параллель сұраныс бірінші болып тіркеп үлгерді: unique (StudentId, CourseId) index қорғайды.
            db.ChangeTracker.Clear();
            if (await db.Enrollments.AnyAsync(x => x.CourseId == courseId && x.StudentId == studentId, cancellationToken)) return false;
            throw;
        }
    }
}
