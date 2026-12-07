using Microsoft.EntityFrameworkCore;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Services.Common;
using Qadam.Services.Implementations;
using Qadam.Tests.Infrastructure;
using static Qadam.Tests.Infrastructure.BusinessAssert;

namespace Qadam.Tests;

/// <summary>Тест жүйесінің тұтастығы: snapshot, тарих, параллель submit, publication status.</summary>
public sealed class TestIntegrityTests
{
    [Fact]
    public async Task EditingPublishedTestAfterStart_DoesNotChangeRunningAttempt()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        var test = await TestData.AddTestAsync(t.Db, d.Course);
        var service = new TestService(t.Db, new AnalyticsService(t.Db));
        var attempt = await service.StartAsync(test.Id, d.Student.Id);
        var questions = await t.Db.Questions.Include(x => x.Options).OrderBy(x => x.Order).ToListAsync();
        var originalCorrect = questions.Select(q => q.Options.Single(o => o.IsCorrect).Id).ToList();

        // Оқытушы attempt басталғаннан кейін дұрыс жауапты, мәтінді және өту балын өзгертеді.
        foreach (var q in questions)
        {
            q.Text = "Өзгертілген сұрақ";
            foreach (var o in q.Options) o.IsCorrect = !o.IsCorrect;
        }
        test.PassingPercentage = 100;
        await t.Db.SaveChangesAsync();

        var result = await service.SubmitAsync(attempt.PublicId, d.Student.Id, new Dictionary<int, int?>
        {
            [questions[0].Id] = originalCorrect[0],
            [questions[1].Id] = originalCorrect[1]
        });

        Assert.Equal(100m, result.Percentage);
        Assert.True(result.Passed); // snapshot-тағы өту балы 50% қолданылды
        Assert.All(result.Answers, a => Assert.StartsWith("Q", a.QuestionSnapshot));
    }

    [Fact]
    public async Task CompletedAttemptHistory_IsNotChangedByLaterEdits()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        var test = await TestData.AddTestAsync(t.Db, d.Course);
        var service = new TestService(t.Db, new AnalyticsService(t.Db));
        var attempt = await service.StartAsync(test.Id, d.Student.Id);
        var questions = await t.Db.Questions.Include(x => x.Options).OrderBy(x => x.Order).ToListAsync();
        var first = await service.SubmitAsync(attempt.PublicId, d.Student.Id, new Dictionary<int, int?> { [questions[0].Id] = questions[0].Options.Single(o => o.IsCorrect).Id });

        // Кейін нұсқалар толық ауыстырылады (оқытушы сұрақты қайта жазды).
        t.Db.AnswerOptions.RemoveRange(questions.SelectMany(x => x.Options));
        questions[0].Text = "Жаңа мәтін";
        test.Title = "Жаңа атау";
        await t.Db.SaveChangesAsync();
        t.Db.ChangeTracker.Clear();

        var stored = await t.Db.TestAttempts.AsNoTracking().Include(x => x.Answers).SingleAsync(x => x.Id == first.Id);
        Assert.Equal(first.Percentage, stored.Percentage);
        Assert.Equal("Test", stored.TestTitleSnapshot);
        Assert.Contains(stored.Answers, a => a.QuestionSnapshot == "Q1" && a.SelectedAnswerSnapshot == "Correct" && a.IsCorrect);
        Assert.All(stored.Answers, a => Assert.Null(a.SelectedAnswerOptionId)); // FK SetNull, мәтін snapshot-та қалды
    }

    [Fact]
    public async Task ConcurrentSubmissions_ProduceSingleResultAndSingleEvent()
    {
        await using var file = new FileTestDatabase(); await file.InitializeAsync();
        Guid publicId; string studentId; int q1, correct1;
        await using (var setup = file.CreateContext())
        {
            var d = await TestData.CreateCourseAsync(setup);
            setup.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
            var test = await TestData.AddTestAsync(setup, d.Course);
            var attempt = await new TestService(setup, new AnalyticsService(setup)).StartAsync(test.Id, d.Student.Id);
            var question = await setup.Questions.Include(x => x.Options).OrderBy(x => x.Order).FirstAsync();
            publicId = attempt.PublicId; studentId = d.Student.Id; q1 = question.Id; correct1 = question.Options.Single(o => o.IsCorrect).Id;
        }

        var tasks = Enumerable.Range(0, 6).Select(async _ =>
        {
            await using var db = file.CreateContext();
            var result = await new TestService(db, new AnalyticsService(db)).SubmitAsync(publicId, studentId, new Dictionary<int, int?> { [q1] = correct1 });
            return result.Id;
        }).ToList();
        var ids = await Task.WhenAll(tasks);

        await using var verify = file.CreateContext();
        Assert.Single(ids.Distinct());
        Assert.Equal(2, await verify.AttemptAnswers.CountAsync());
        Assert.Equal(1, await verify.AnalyticsEvents.CountAsync(x => x.SourceType == "TestAttempt"));
        Assert.Equal(50m, (await verify.TestAttempts.SingleAsync()).Percentage);
    }

    [Fact]
    public async Task DuplicateSubmit_RecordsAnalyticsEventOnce()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        var test = await TestData.AddTestAsync(t.Db, d.Course);
        var service = new TestService(t.Db, new AnalyticsService(t.Db));
        var attempt = await service.StartAsync(test.Id, d.Student.Id);
        await service.SubmitAsync(attempt.PublicId, d.Student.Id, new Dictionary<int, int?>());
        await service.SubmitAsync(attempt.PublicId, d.Student.Id, new Dictionary<int, int?>());
        var events = await t.Db.AnalyticsEvents.Where(x => x.SourceType == "TestAttempt").ToListAsync();
        Assert.Single(events);
        Assert.Equal(AnalyticsEventTypes.TestCompleted, events[0].EventType);
        Assert.Equal(AnalyticsEventKeys.TestCompleted(attempt.Id), events[0].EventKey);
    }

    [Fact]
    public async Task DraftTest_CannotBeStarted_AndNotEnrolledStudentIsRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        var test = await TestData.AddTestAsync(t.Db, d.Course);
        var service = new TestService(t.Db, new AnalyticsService(t.Db));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.StartAsync(test.Id, d.Student.Id));

        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        test.Status = PublicationStatus.Draft;
        await t.Db.SaveChangesAsync();
        await AssertBusinessRuleAsync(() => service.StartAsync(test.Id, d.Student.Id));
    }

    [Fact]
    public async Task AnswerForQuestionOutsideAttempt_IsRejected()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        var test = await TestData.AddTestAsync(t.Db, d.Course);
        var service = new TestService(t.Db, new AnalyticsService(t.Db));
        var attempt = await service.StartAsync(test.Id, d.Student.Id);
        await AssertBusinessRuleAsync(() => service.SubmitAsync(attempt.PublicId, d.Student.Id, new Dictionary<int, int?> { [999999] = 1 }));
        Assert.False((await t.Db.TestAttempts.AsNoTracking().SingleAsync()).IsCompleted);
    }

    [Fact]
    public async Task OtherStudent_CannotSubmitSomeoneElsesAttempt()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        var other = TestData.NewUser("other-student");
        t.Db.Users.Add(other);
        var test = await TestData.AddTestAsync(t.Db, d.Course);
        var service = new TestService(t.Db, new AnalyticsService(t.Db));
        var attempt = await service.StartAsync(test.Id, d.Student.Id);
        await AssertBusinessRuleAsync(() => service.SubmitAsync(attempt.PublicId, other.Id, new Dictionary<int, int?>()));
    }

    [Fact]
    public async Task StartTwice_ReturnsSameActiveAttempt()
    {
        await using var t = new TestDatabase(); await t.InitializeAsync(); var d = await TestData.CreateCourseAsync(t.Db);
        t.Db.Enrollments.Add(new Enrollment { CourseId = d.Course.Id, StudentId = d.Student.Id });
        var test = await TestData.AddTestAsync(t.Db, d.Course);
        var service = new TestService(t.Db, new AnalyticsService(t.Db));
        var first = await service.StartAsync(test.Id, d.Student.Id);
        var second = await service.StartAsync(test.Id, d.Student.Id);
        Assert.Equal(first.PublicId, second.PublicId);
        Assert.Equal(1, await t.Db.TestAttempts.CountAsync());
    }
}
