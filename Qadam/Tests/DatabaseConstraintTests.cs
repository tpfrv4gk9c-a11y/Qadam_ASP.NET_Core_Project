using Microsoft.EntityFrameworkCore;
using Qadam.Models.Analytics;
using Qadam.Models.Gamification;
using Qadam.Models.Learning;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

public sealed class DatabaseConstraintTests
{
    [Fact]
    public async Task DuplicateEnrollment_IsRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.AddRange(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id }, new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        await Assert.ThrowsAsync<DbUpdateException>(() => t.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task DuplicateProgress_IsRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.ResourceProgress.AddRange(new ResourceProgress { ResourceId = d.Resource.Id, StudentId = d.Student.Id }, new ResourceProgress { ResourceId = d.Resource.Id, StudentId = d.Student.Id });
        await Assert.ThrowsAsync<DbUpdateException>(() => t.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task DuplicateAchievement_IsRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        var achievement = new Achievement { Code = "A", Name = "A", Description = "A" }; t.Db.Achievements.Add(achievement); await t.Db.SaveChangesAsync();
        t.Db.UserAchievements.AddRange(new UserAchievement { UserId = d.Student.Id, AchievementId = achievement.Id }, new UserAchievement { UserId = d.Student.Id, AchievementId = achievement.Id });
        await Assert.ThrowsAsync<DbUpdateException>(() => t.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task DuplicateAnalyticsEvent_IsRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.AnalyticsEvents.AddRange(new AnalyticsEvent { EventKey = "same", UserId = d.Student.Id, EventType = "X", SourceType = "X", SourceId = "1" }, new AnalyticsEvent { EventKey = "same", UserId = d.Student.Id, EventType = "X", SourceType = "X", SourceId = "1" });
        await Assert.ThrowsAsync<DbUpdateException>(() => t.Db.SaveChangesAsync());
    }
}
