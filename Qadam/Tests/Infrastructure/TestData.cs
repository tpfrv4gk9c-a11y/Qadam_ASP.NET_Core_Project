using Qadam.Data;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Identity;
using Qadam.Models.Learning;

namespace Qadam.Tests.Infrastructure;

public static class TestData
{
    public static async Task<(ApplicationUser Teacher, ApplicationUser Student, Course Course, Resource Resource)> CreateCourseAsync(ApplicationDbContext db)
    {
        var teacher = new ApplicationUser { Id = "teacher", UserName = "teacher@test", NormalizedUserName = "TEACHER@TEST", Email = "teacher@test", NormalizedEmail = "TEACHER@TEST", FullName = "Teacher" };
        var student = new ApplicationUser { Id = "student", UserName = "student@test", NormalizedUserName = "STUDENT@TEST", Email = "student@test", NormalizedEmail = "STUDENT@TEST", FullName = "Student" };
        var category = new CourseCategory { Name = "Test", Slug = "test" };
        var course = new Course { Title = "Test Course", Slug = "test-course", ShortDescription = "Short", Description = "Description", Teacher = teacher, Category = category, Status = PublicationStatus.Published, PublishedAt = DateTime.UtcNow };
        var topic = new Topic { Title = "Topic", Order = 1, Status = PublicationStatus.Published };
        var resource = new Resource { Title = "Lesson", Order = 1, Type = ResourceType.TextLesson, Content = "Content", Status = PublicationStatus.Published };
        topic.Resources.Add(resource); course.Topics.Add(topic);
        db.Users.AddRange(teacher, student); db.Courses.Add(course); await db.SaveChangesAsync();
        return (teacher, student, course, resource);
    }

    public static ApplicationUser NewUser(string id) => new()
    {
        Id = id, UserName = $"{id}@test", NormalizedUserName = $"{id}@TEST".ToUpperInvariant(),
        Email = $"{id}@test", NormalizedEmail = $"{id}@TEST".ToUpperInvariant(), FullName = id
    };

    public static async Task<Test> AddTestAsync(ApplicationDbContext db, Course course)
    {
        var test = new Test { CourseId = course.Id, Title = "Test", Status = PublicationStatus.Published, PassingPercentage = 50, TimeLimitMinutes = 30 };
        for (var i = 1; i <= 2; i++)
        {
            var q = new Question { Text = $"Q{i}", Order = i, Points = 1, Explanation = $"E{i}" };
            q.Options.Add(new AnswerOption { Text = "Correct", IsCorrect = true, Order = 1 });
            q.Options.Add(new AnswerOption { Text = "Wrong", IsCorrect = false, Order = 2 });
            test.Questions.Add(q);
        }
        db.Tests.Add(test); await db.SaveChangesAsync(); return test;
    }
}
