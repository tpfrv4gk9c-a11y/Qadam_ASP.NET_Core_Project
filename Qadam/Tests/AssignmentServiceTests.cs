using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Identity;
using Qadam.Models.Learning;
using Qadam.Services.Implementations;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

public sealed class AssignmentServiceTests
{
    [Fact]
    public async Task StudentSubmits_AndOwnerTeacherGrades()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id }); var assignment = new Assignment { CourseId = d.Course.Id, Title = "A", Description = "D", MaxScore = 100, Status = AssignmentStatus.Published }; t.Db.Assignments.Add(assignment); await t.Db.SaveChangesAsync();
        var service = new AssignmentService(t.Db, new AnalyticsService(t.Db)); var submission = await service.SubmitAsync(assignment.Id, d.Student.Id, "answer", null, null);
        var graded = await service.GradeAsync(submission.Id, d.Teacher.Id, 90, "Жақсы", false);
        Assert.Equal(90, graded.Score); Assert.Equal(SubmissionStatus.Graded, graded.Status);
    }

    [Fact]
    public async Task DuplicateSubmissionWithoutRevision_IsRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id }); var a = new Assignment { CourseId = d.Course.Id, Title = "A", Description = "D", Status = AssignmentStatus.Published }; t.Db.Assignments.Add(a); await t.Db.SaveChangesAsync();
        var service = new AssignmentService(t.Db, new AnalyticsService(t.Db)); await service.SubmitAsync(a.Id, d.Student.Id, "one", null, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SubmitAsync(a.Id, d.Student.Id, "two", null, null));
    }

    [Fact]
    public async Task OtherTeacherCannotGrade_AndInvalidScoreIsRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        var other = new ApplicationUser { Id = "other", UserName = "other", NormalizedUserName = "OTHER", Email = "other@test", NormalizedEmail = "OTHER@TEST", FullName = "Other" }; t.Db.Users.Add(other);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id }); var a = new Assignment { CourseId = d.Course.Id, Title = "A", Description = "D", MaxScore = 10, Status = AssignmentStatus.Published }; t.Db.Assignments.Add(a); await t.Db.SaveChangesAsync();
        var service = new AssignmentService(t.Db, new AnalyticsService(t.Db)); var s = await service.SubmitAsync(a.Id, d.Student.Id, "one", null, null);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GradeAsync(s.Id, other.Id, 5, null, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GradeAsync(s.Id, d.Teacher.Id, 11, null, false));
    }
}
