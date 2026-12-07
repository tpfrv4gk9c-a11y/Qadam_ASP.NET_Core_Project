using System.Net;
using Microsoft.EntityFrameworkCore;
using Qadam.Data.Identity;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>
/// Қорғау сценарийінің Phase 01 бөлігі нақты HTTP pipeline арқылы (MVC, anti-forgery, cookie, Identity, SQLite):
/// Admin → Teacher құру → курс/тақырып/материал/тест/тапсырма → жариялау → Student тіркелу → оқу → тест → тапсырма → бағалау → dashboard.
/// </summary>
public sealed class EndToEndFlowTests(QadamWebFactory factory) : IClassFixture<QadamWebFactory>
{
    [Fact]
    public async Task FullPhase01Scenario_WorksThroughRealHttpPipeline()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminEmail = $"admin-{suffix}@qadam.test";
        var teacherEmail = $"teacher-{suffix}@qadam.test";
        var studentEmail = $"student-{suffix}@qadam.test";
        var courseTitle = $"E2E Python курсы {suffix}";
        await factory.CreateUserAsync(adminEmail, Roles.Admin, fullName: "Жүйе әкімшісі");
        var categoryId = await factory.WithDbAsync(async db =>
        {
            var category = await db.CourseCategories.FirstOrDefaultAsync() ?? new CourseCategory { Name = "Бағдарламалау", Slug = "programming" };
            if (category.Id == 0) { db.CourseCategories.Add(category); await db.SaveChangesAsync(); }
            return category.Id;
        });

        // 1–2. Admin кіреді және Teacher аккаунтын құрады.
        var admin = factory.CreateBrowserClient();
        Assert.Equal("/Admin", (await admin.LoginAsync(adminEmail)).Location());
        var createTeacher = await admin.PostFormAsync("/Admin/Users/CreateTeacher", "/Admin/Users/CreateTeacher",
            new Dictionary<string, string> { ["FullName"] = "Айжан Оқытушы", ["Email"] = teacherEmail, ["Password"] = TestUsers.Password });
        Assert.Equal(HttpStatusCode.Redirect, createTeacher.StatusCode);

        // 3–4. Teacher кіреді және курс құрады (draft).
        var teacher = factory.CreateBrowserClient();
        Assert.Equal("/Teacher", (await teacher.LoginAsync(teacherEmail)).Location());
        var createCourse = await teacher.PostFormAsync("/Teacher/Courses/Create", "/Teacher/Courses/Create", new Dictionary<string, string>
        {
            ["Title"] = courseTitle, ["ShortDescription"] = "Python негіздері E2E", ["Description"] = "Толық сипаттама",
            ["CategoryId"] = categoryId.ToString(), ["Difficulty"] = nameof(CourseDifficulty.Beginner)
        });
        Assert.Equal(HttpStatusCode.Redirect, createCourse.StatusCode);
        var courseId = await factory.WithDbAsync(db => db.Courses.Where(x => x.Title == courseTitle).Select(x => x.Id).SingleAsync());
        var managePage = $"/Teacher/Content/Manage?courseId={courseId}";
        Assert.Equal(PublicationStatus.Draft, await factory.WithDbAsync(db => db.Courses.Where(x => x.Id == courseId).Select(x => x.Status).SingleAsync()));

        // 5. Тақырып қосу.
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostFormAsync(managePage, "/Teacher/Content/AddTopic",
            new Dictionary<string, string> { ["courseId"] = courseId.ToString(), ["Title"] = "Айнымалылар", ["Description"] = "Негізгі типтер" })).StatusCode);
        var topicId = await factory.WithDbAsync(db => db.Topics.Where(x => x.CourseId == courseId).Select(x => x.Id).SingleAsync());

        // 6. Материал қосу.
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostFormAsync(managePage, "/Teacher/Content/AddResource", new List<KeyValuePair<string, string>>
        {
            new("TopicId", topicId.ToString()), new("Title", "int және str"), new("Type", nameof(ResourceType.TextLesson)),
            new("Content", "## Түсіндірме\nPython-да типтер динамикалық.\n\n```python\nage = 17\n```"), new("IsRequired", "true"), new("IsRequired", "false")
        })).StatusCode);
        var resourceId = await factory.WithDbAsync(db => db.Resources.Where(x => x.TopicId == topicId).Select(x => x.Id).SingleAsync());

        // 7–8. Тест құру, сұрақтар мен жауаптар қосу, жариялау.
        var createTest = await teacher.PostFormAsync($"/Teacher/Tests?courseId={courseId}", "/Teacher/Tests/Create", new Dictionary<string, string>
        {
            ["courseId"] = courseId.ToString(), ["Title"] = "Типтер тесті", ["PassingPercentage"] = "50", ["TimeLimitMinutes"] = "15"
        });
        Assert.Equal(HttpStatusCode.Redirect, createTest.StatusCode);
        var testId = await factory.WithDbAsync(db => db.Tests.Where(x => x.CourseId == courseId).Select(x => x.Id).SingleAsync());
        var testPage = $"/Teacher/Tests/Manage/{testId}";
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostFormAsync(testPage, "/Teacher/Tests/AddQuestion", new Dictionary<string, string>
        {
            ["testId"] = testId.ToString(), ["Text"] = "input() қандай тип қайтарады?", ["Type"] = nameof(QuestionType.SingleChoice), ["Points"] = "1",
            ["Options[0]"] = "int", ["Options[1]"] = "str", ["Options[2]"] = "float", ["Options[3]"] = "", ["CorrectOptionIndex"] = "1"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostFormAsync(testPage, "/Teacher/Tests/AddQuestion", new Dictionary<string, string>
        {
            ["testId"] = testId.ToString(), ["Text"] = "7 // 2 нәтижесі 3 болады.", ["Type"] = nameof(QuestionType.TrueFalse), ["Points"] = "1", ["TrueFalseAnswer"] = "true"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostFormAsync(testPage, "/Teacher/Tests/Publish", new Dictionary<string, string> { ["id"] = testId.ToString() })).StatusCode);

        // 9. Тапсырма құру және жариялау.
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostFormAsync($"/Teacher/Assignments?courseId={courseId}", "/Teacher/Assignments/Create", new List<KeyValuePair<string, string>>
        {
            new("courseId", courseId.ToString()), new("Title", "Калькулятор"), new("Description", "Екі санды қосатын бағдарлама"),
            new("MaxScore", "10"), new("Publish", "true"), new("Publish", "false")
        })).StatusCode);
        var assignmentId = await factory.WithDbAsync(db => db.Assignments.Where(x => x.CourseId == courseId).Select(x => x.Id).SingleAsync());

        // 10. Курсты жариялау.
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostFormAsync("/Teacher/Courses", "/Teacher/Courses/Publish", new Dictionary<string, string> { ["id"] = courseId.ToString() })).StatusCode);
        var slug = await factory.WithDbAsync(db => db.Courses.Where(x => x.Id == courseId && x.Status == PublicationStatus.Published).Select(x => x.Slug).SingleAsync());

        // 11–12. Student тіркеледі (автоматты кіреді).
        var student = factory.CreateBrowserClient();
        var register = await student.PostFormAsync("/Account/Register", "/Account/Register", new Dictionary<string, string>
        {
            ["FullName"] = "Ерлан Студент", ["Email"] = studentEmail, ["Password"] = TestUsers.Password, ["ConfirmPassword"] = TestUsers.Password
        });
        Assert.Equal("/Student", register.Location());

        // 13. Курсты каталогтан іздеу арқылы табады.
        var catalog = await (await student.GetAsync($"/Courses?Search={Uri.EscapeDataString(suffix)}")).Content.ReadAsStringAsync();
        Assert.Contains(courseTitle, catalog);

        // 14. Курсқа тіркеледі (қайталап тіркелу қорғалған).
        var detailsPage = $"/Courses/Details?slug={slug}";
        Assert.Equal($"/Student/Learning/Course/{courseId}", (await student.PostFormAsync(detailsPage, "/Courses/Enroll", new Dictionary<string, string> { ["id"] = courseId.ToString() })).Location());
        Assert.Equal(HttpStatusCode.Redirect, (await student.PostFormAsync($"/Student/Learning/Course/{courseId}", "/Courses/Enroll", new Dictionary<string, string> { ["id"] = courseId.ToString() })).StatusCode);
        Assert.Equal(1, await factory.WithDbAsync(db => db.Enrollments.CountAsync(x => x.CourseId == courseId)));

        // 15–17. Сабақты ашады, аяқтайды, прогресс 0% → 100%.
        Assert.Contains("0%", await (await student.GetAsync($"/Student/Learning/Course/{courseId}")).Content.ReadAsStringAsync());
        var lesson = await (await student.GetAsync($"/Student/Learning/Resource/{resourceId}")).Content.ReadAsStringAsync();
        Assert.Contains("Python-да типтер динамикалық.", lesson);
        Assert.Contains("<pre class=\"code-block\"", lesson);
        Assert.Equal(HttpStatusCode.Redirect, (await student.PostFormAsync($"/Student/Learning/Resource/{resourceId}", "/Student/Learning/Complete", new Dictionary<string, string> { ["id"] = resourceId.ToString() })).StatusCode);
        Assert.Contains("100%", await (await student.GetAsync($"/Student/Learning/Course/{courseId}")).Content.ReadAsStringAsync());

        // 18–19. Тест тапсырады, нәтижені көреді (серверде бағаланады).
        var start = await student.PostFormAsync($"/Student/Learning/Course/{courseId}", "/Student/Tests/Start", new Dictionary<string, string> { ["id"] = testId.ToString() });
        var takeUrl = start.Location()!;
        Assert.StartsWith("/Student/Tests/Take/", takeUrl);
        var takeHtml = await (await student.GetAsync(takeUrl)).Content.ReadAsStringAsync();
        Assert.DoesNotContain("IsCorrect", takeHtml);
        var answers = await factory.WithDbAsync(db => db.Questions.Where(x => x.TestId == testId)
            .Select(q => new { q.Id, Correct = q.Options.Where(o => o.IsCorrect).Select(o => o.Id).Single(), Wrong = q.Options.Where(o => !o.IsCorrect).Select(o => o.Id).First() })
            .ToListAsync());
        var attemptId = takeUrl.Split('/').Last();
        var submit = await student.PostFormAsync(takeUrl, "/Student/Tests/Submit", new List<KeyValuePair<string, string>>
        {
            new("attemptId", attemptId), new($"answers[{answers[0].Id}]", answers[0].Correct.ToString()), new($"answers[{answers[1].Id}]", answers[1].Wrong.ToString())
        });
        Assert.Equal($"/Student/Tests/Result/{attemptId}", submit.Location());
        var result = await (await student.GetAsync(submit.Location())).Content.ReadAsStringAsync();
        Assert.Contains("50%", result);
        Assert.Contains("Дұрыс жауап:", result);

        // 20. Тапсырманы тапсырады (код серверде орындалмайды).
        Assert.Equal(HttpStatusCode.Redirect, (await student.PostFormAsync($"/Student/Assignments/Details/{assignmentId}", "/Student/Assignments/Submit", new Dictionary<string, string>
        {
            ["AssignmentId"] = assignmentId.ToString(), ["TextAnswer"] = "Шешім түсіндірмесі", ["CodeAnswer"] = "print(int(input()) + int(input()))"
        })).StatusCode);
        var submissionId = await factory.WithDbAsync(db => db.Submissions.Where(x => x.AssignmentId == assignmentId).Select(x => x.Id).SingleAsync());

        // 21–22. Teacher тапсырманы бағалайды.
        var submissionsPage = $"/Teacher/Assignments/Submissions/{assignmentId}";
        // Код тек мәтін ретінде (HTML-encoded) көрсетіледі — декодтағанда бастапқы мәтін шығады.
        Assert.Contains("print(int(input()) + int(input()))", WebUtility.HtmlDecode(await (await teacher.GetAsync(submissionsPage)).Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostFormAsync(submissionsPage, "/Teacher/Assignments/Grade", new List<KeyValuePair<string, string>>
        {
            new("SubmissionId", submissionId.ToString()), new("Score", "9"), new("Feedback", "Жақсы, енгізуді тексеруді қосыңыз."), new("RevisionRequired", "false")
        })).StatusCode);

        // 23. Teacher dashboard студент нәтижесін көрсетеді.
        var dashboard = await (await teacher.GetAsync("/Teacher/Dashboard")).Content.ReadAsStringAsync();
        Assert.Contains("Ерлан Студент", dashboard);
        Assert.Contains("Типтер тесті", dashboard);
        Assert.Contains("9/10", dashboard);
        var students = await (await teacher.GetAsync($"/Teacher/Courses/Students/{courseId}")).Content.ReadAsStringAsync();
        Assert.Contains("100%", students);

        // 24. Student баға мен пікірді көреді; dashboard нақты деректерден.
        var assignmentPage = await (await student.GetAsync($"/Student/Assignments/Details/{assignmentId}")).Content.ReadAsStringAsync();
        Assert.Contains("Баға: 9 / 10", assignmentPage);
        Assert.Contains("Жақсы, енгізуді тексеруді қосыңыз.", assignmentPage);
        var studentDashboard = await (await student.GetAsync("/Student/Dashboard")).Content.ReadAsStringAsync();
        Assert.Contains("Аяқталды", studentDashboard);
        Assert.Contains("Тапсырма бағаланды", studentDashboard);

        // Analytics оқиғалары әр нақты әрекетке дәл бір рет жазылды.
        var events = await factory.WithDbAsync(db => db.AnalyticsEvents.Where(x => x.User.Email == studentEmail).Select(x => x.EventType).ToListAsync());
        Assert.Equal(["AssignmentGraded", "AssignmentSubmitted", "CourseEnrolled", "ResourceCompleted", "TestPassed"], events.Order().ToArray());
    }
}
