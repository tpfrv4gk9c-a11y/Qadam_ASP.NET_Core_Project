using Qadam.Models.Learning;
using Qadam.Services.Implementations;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

public sealed class ProgressServiceTests
{
    [Fact]
    public async Task Completion_IsIdempotent_AndProgressIsCalculated()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id }); await t.Db.SaveChangesAsync();
        var analytics = new AnalyticsService(t.Db); var service = new ProgressService(t.Db, analytics);
        Assert.True(await service.CompleteResourceAsync(d.Resource.Id, d.Student.Id));
        Assert.False(await service.CompleteResourceAsync(d.Resource.Id, d.Student.Id));
        Assert.Equal(100m, await service.GetCourseProgressAsync(d.Course.Id, d.Student.Id));
        Assert.Single(t.Db.AnalyticsEvents);
    }

    [Fact]
    public async Task CourseWithoutPublishedResources_HasZeroProgress()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db); d.Resource.Status = Qadam.Models.Common.PublicationStatus.Archived; await t.Db.SaveChangesAsync();
        var service = new ProgressService(t.Db, new AnalyticsService(t.Db));
        Assert.Equal(0m, await service.GetCourseProgressAsync(d.Course.Id, d.Student.Id));
    }
}
