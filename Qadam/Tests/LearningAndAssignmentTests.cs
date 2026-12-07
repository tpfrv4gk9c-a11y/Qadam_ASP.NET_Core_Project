using Microsoft.EntityFrameworkCore;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Services.Common;
using Qadam.Services.Implementations;
using Qadam.Tests.Infrastructure;
using static Qadam.Tests.Infrastructure.BusinessAssert;

namespace Qadam.Tests;

/// <summary>Enrollment, прогресс, publication status және тапсырма бизнес-ережелері.</summary>
public sealed class LearningAndAssignmentTests
{
    [Fact]
    public async Task DuplicateEnrollment_IsIdempotent_WithSingleAnalyticsEvent()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        var service = new EnrollmentService(t.Db, new AnalyticsService(t.Db));
        Assert.True(await service.EnrollAsync(d.Course.Id, d.Student.Id));
        Assert.False(await service.EnrollAsync(d.Course.Id, d.Student.Id));
        Assert.Equal(1, await t.Db.Enrollments.CountAsync());
        Assert.Equal(1, await t.Db.AnalyticsEvents.CountAsync(x => x.EventType == AnalyticsEventTypes.CourseEnrolled));
    }

    [Theory]
    [InlineData(PublicationStatus.Draft)]
    [InlineData(PublicationStatus.Archived)]
    public async Task EnrollmentInUnpublishedCourse_IsRejected(PublicationStatus status)
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        d.Course.Status = status; await t.Db.SaveChangesAsync();
        var service = new EnrollmentService(t.Db, new AnalyticsService(t.Db));
        await AssertBusinessRuleAsync(() => service.EnrollAsync(d.Course.Id, d.Student.Id));
        Assert.Equal(0, await t.Db.Enrollments.CountAsync());
    }

    [Fact]
    public async Task ResourceInDraftTopic_CannotBeCompleted_AndIsExcludedFromProgress()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        var hiddenTopic = new Topic { CourseId = d.Course.Id, Title = "Hidden", Order = 2, Status = PublicationStatus.Draft };
        var hidden = new Resource { Title = "Hidden lesson", Order = 1, Content = "x", Status = PublicationStatus.Published };
        hiddenTopic.Resources.Add(hidden);
        t.Db.Topics.Add(hiddenTopic);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        await t.Db.SaveChangesAsync();
        var service = new ProgressService(t.Db, new AnalyticsService(t.Db));

        await AssertBusinessRuleAsync(() => service.CompleteResourceAsync(hidden.Id, d.Student.Id));
        await service.CompleteResourceAsync(d.Resource.Id, d.Student.Id);
        Assert.Equal(100m, await service.GetCourseProgressAsync(d.Course.Id, d.Student.Id));
    }

    [Fact]
    public async Task CourseProgress_IsCalculatedFromRequiredPublishedResources()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        var topic = await t.Db.Topics.SingleAsync();
        topic.Resources.Add(new Resource { Title = "L2", Order = 2, Content = "x", Status = PublicationStatus.Published });
        topic.Resources.Add(new Resource { Title = "L3", Order = 3, Content = "x", Status = PublicationStatus.Published });
        topic.Resources.Add(new Resource { Title = "Optional", Order = 4, Content = "x", Status = PublicationStatus.Published, IsRequired = false });
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        await t.Db.SaveChangesAsync();
        var service = new ProgressService(t.Db, new AnalyticsService(t.Db));
        await service.CompleteResourceAsync(d.Resource.Id, d.Student.Id);
        Assert.Equal(33.33m, await service.GetCourseProgressAsync(d.Course.Id, d.Student.Id));
        var map = await service.GetCoursesProgressAsync([d.Course.Id], d.Student.Id);
        Assert.Equal(33.33m, map[d.Course.Id]);
    }

    [Fact]
    public async Task NotEnrolledStudent_CannotCompleteResource()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        var service = new ProgressService(t.Db, new AnalyticsService(t.Db));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CompleteResourceAsync(d.Resource.Id, d.Student.Id));
        Assert.Equal(0, await t.Db.ResourceProgress.CountAsync());
        Assert.Equal(0, await t.Db.AnalyticsEvents.CountAsync());
    }

    [Fact]
    public async Task RevisionRequired_AllowsResubmission_AndOldRevisionCannotBeGraded()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        var a = new Assignment { CourseId = d.Course.Id, Title = "A", Description = "D", MaxScore = 10, Status = AssignmentStatus.Published };
        t.Db.Assignments.Add(a); await t.Db.SaveChangesAsync();
        var service = new AssignmentService(t.Db, new AnalyticsService(t.Db));

        var first = await service.SubmitAsync(a.Id, d.Student.Id, "v1", null, null);
        await service.GradeAsync(first.Id, d.Teacher.Id, 4, "Қайта жасаңыз", revisionRequired: true);
        var second = await service.SubmitAsync(a.Id, d.Student.Id, null, "int main() {}", "https://github.com/example/repo");
        Assert.Equal(2, second.Revision);
        await AssertBusinessRuleAsync(() => service.GradeAsync(first.Id, d.Teacher.Id, 9, null, false));
        var graded = await service.GradeAsync(second.Id, d.Teacher.Id, 9, "Жақсы", false);
        Assert.Equal(SubmissionStatus.Graded, graded.Status);
        Assert.Equal(2, await t.Db.AnalyticsEvents.CountAsync(x => x.EventType == AnalyticsEventTypes.AssignmentSubmitted));
    }

    [Fact]
    public async Task Regrade_UpdatesScoreWithoutDuplicateGradedEvent()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        var a = new Assignment { CourseId = d.Course.Id, Title = "A", Description = "D", MaxScore = 100, Status = AssignmentStatus.Published };
        t.Db.Assignments.Add(a); await t.Db.SaveChangesAsync();
        var service = new AssignmentService(t.Db, new AnalyticsService(t.Db));
        var s = await service.SubmitAsync(a.Id, d.Student.Id, "answer", null, null);
        await service.GradeAsync(s.Id, d.Teacher.Id, 70, null, false);
        var regraded = await service.GradeAsync(s.Id, d.Teacher.Id, 85, "Түзетілді", false);
        Assert.Equal(85, regraded.Score);
        Assert.Equal(1, await t.Db.AnalyticsEvents.CountAsync(x => x.EventType == AnalyticsEventTypes.AssignmentGraded));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task InvalidGrade_IsRejected(int score)
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        var a = new Assignment { CourseId = d.Course.Id, Title = "A", Description = "D", MaxScore = 100, Status = AssignmentStatus.Published };
        t.Db.Assignments.Add(a); await t.Db.SaveChangesAsync();
        var service = new AssignmentService(t.Db, new AnalyticsService(t.Db));
        var s = await service.SubmitAsync(a.Id, d.Student.Id, "answer", null, null);
        await AssertBusinessRuleAsync(() => service.GradeAsync(s.Id, d.Teacher.Id, score, null, false));
        Assert.Null((await t.Db.Submissions.AsNoTracking().SingleAsync()).Score);
    }

    [Fact]
    public async Task SubmissionAfterDeadline_UnsafeUrl_EmptyAnswer_AndDraftAssignment_AreRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        var late = new Assignment { CourseId = d.Course.Id, Title = "Late", Description = "D", Status = AssignmentStatus.Published, DueDate = DateTime.UtcNow.AddMinutes(-1) };
        var open = new Assignment { CourseId = d.Course.Id, Title = "Open", Description = "D", Status = AssignmentStatus.Published };
        var draft = new Assignment { CourseId = d.Course.Id, Title = "Draft", Description = "D", Status = AssignmentStatus.Draft };
        t.Db.Assignments.AddRange(late, open, draft); await t.Db.SaveChangesAsync();
        var service = new AssignmentService(t.Db, new AnalyticsService(t.Db));

        await AssertBusinessRuleAsync(() => service.SubmitAsync(late.Id, d.Student.Id, "x", null, null));
        await AssertBusinessRuleAsync(() => service.SubmitAsync(open.Id, d.Student.Id, null, null, "javascript:alert(1)"));
        await AssertBusinessRuleAsync(() => service.SubmitAsync(open.Id, d.Student.Id, "  ", "", null));
        await AssertBusinessRuleAsync(() => service.SubmitAsync(draft.Id, d.Student.Id, "x", null, null));
        Assert.Equal(0, await t.Db.Submissions.CountAsync());
    }

    [Fact]
    public async Task NotEnrolledStudent_CannotSubmitAssignment()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        var a = new Assignment { CourseId = d.Course.Id, Title = "A", Description = "D", Status = AssignmentStatus.Published };
        t.Db.Assignments.Add(a); await t.Db.SaveChangesAsync();
        var service = new AssignmentService(t.Db, new AnalyticsService(t.Db));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SubmitAsync(a.Id, d.Student.Id, "x", null, null));
    }

    [Fact]
    public async Task LessonContentParser_EncodesNothingAndSplitsBlocks()
    {
        var blocks = LessonContentParser.Parse("## Тақырып\nМәтін <script>alert(1)</script>\n\n- бір\n- екі\n\n```cpp\nint main() {}\n\nreturn 0;\n```");
        Assert.Equal([LessonBlockKind.Heading, LessonBlockKind.Paragraph, LessonBlockKind.List, LessonBlockKind.Code], blocks.Select(x => x.Kind));
        Assert.Equal("cpp", blocks[3].Language);
        Assert.Contains("\n\nreturn 0;", blocks[3].Text);
        // Парсер HTML құрмайды: мәтін Razor-да encode етіледі.
        Assert.Contains("<script>", blocks[1].Text);
        await Task.CompletedTask;
    }
}
