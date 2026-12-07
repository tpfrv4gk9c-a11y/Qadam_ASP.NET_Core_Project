using Microsoft.EntityFrameworkCore;
using Qadam.Models.Learning;
using Qadam.Services.Implementations;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

public sealed class TestServiceTests
{
    [Fact]
    public async Task Score_IsCalculatedOnServer_AndSnapshotsAreStored()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id }); var test = await TestData.AddTestAsync(t.Db, d.Course); await t.Db.SaveChangesAsync();
        var service = new TestService(t.Db, new AnalyticsService(t.Db)); var attempt = await service.StartAsync(test.Id, d.Student.Id);
        var questions = await t.Db.Questions.Include(x => x.Options).OrderBy(x => x.Order).ToListAsync();
        var result = await service.SubmitAsync(attempt.PublicId, d.Student.Id, new Dictionary<int, int?> { [questions[0].Id] = questions[0].Options.Single(x => x.IsCorrect).Id, [questions[1].Id] = questions[1].Options.Single(x => !x.IsCorrect).Id });
        Assert.Equal(50m, result.Percentage); Assert.True(result.Passed); Assert.Equal(2, result.Answers.Count); Assert.All(result.Answers, x => Assert.NotEmpty(x.CorrectAnswerSnapshot));
    }

    [Fact]
    public async Task DuplicateSubmit_ReturnsSameCompletedAttempt()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id }); var test = await TestData.AddTestAsync(t.Db, d.Course); await t.Db.SaveChangesAsync();
        var service = new TestService(t.Db, new AnalyticsService(t.Db)); var attempt = await service.StartAsync(test.Id, d.Student.Id);
        var first = await service.SubmitAsync(attempt.PublicId, d.Student.Id, new Dictionary<int, int?>()); var second = await service.SubmitAsync(attempt.PublicId, d.Student.Id, new Dictionary<int, int?>());
        Assert.Equal(first.Id, second.Id); Assert.Equal(2, await t.Db.AttemptAnswers.CountAsync());
    }

    [Fact]
    public async Task AnswerFromAnotherQuestion_IsRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id }); var test = await TestData.AddTestAsync(t.Db, d.Course); await t.Db.SaveChangesAsync();
        var questions = await t.Db.Questions.Include(x => x.Options).OrderBy(x => x.Order).ToListAsync(); var service = new TestService(t.Db, new AnalyticsService(t.Db)); var attempt = await service.StartAsync(test.Id, d.Student.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SubmitAsync(attempt.PublicId, d.Student.Id, new Dictionary<int, int?> { [questions[0].Id] = questions[1].Options.First().Id }));
    }

    [Fact]
    public async Task ExpiredAttempt_IsRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id }); var test = await TestData.AddTestAsync(t.Db, d.Course); test.TimeLimitMinutes = 1; await t.Db.SaveChangesAsync();
        var service = new TestService(t.Db, new AnalyticsService(t.Db)); var attempt = await service.StartAsync(test.Id, d.Student.Id); attempt.StartedAt = DateTime.UtcNow.AddMinutes(-2); await t.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SubmitAsync(attempt.PublicId, d.Student.Id, new Dictionary<int, int?>()));
    }
}
