using System.Net;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>
/// Профиль, Teacher CRUD (reorder, edit, сұрақ өшіру, MaxScore guard), Admin модерациясы және каталог беттеуі —
/// нақты HTTP pipeline арқылы (cookie + antiforgery).
/// </summary>
public sealed class ManagementIntegrationTests(QadamWebFactory factory) : IClassFixture<QadamWebFactory>
{
    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}@test.local";

    [Fact]
    public async Task Profile_UpdateAndPasswordChange_Work_AndOldPasswordStopsWorking()
    {
        var email = Unique("profile");
        await factory.CreateUserAsync(email, Roles.Student, fullName: "Бастапқы Аты");
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(email);

        var update = await client.PostFormAsync("/Profile", "/Profile", new Dictionary<string, string> { ["FullName"] = "Жаңа Аты-жөні", ["Biography"] = "Python үйреніп жүрмін" });
        Assert.Equal(HttpStatusCode.Redirect, update.StatusCode);
        Assert.Equal("Жаңа Аты-жөні", await factory.WithDbAsync(db => db.Users.Where(x => x.Email == email).Select(x => x.FullName).SingleAsync()));
        Assert.Contains("Python үйреніп жүрмін", await (await client.GetAsync("/Profile")).Content.ReadAsStringAsync());

        var wrong = await client.PostFormAsync("/Profile/ChangePassword", "/Profile/ChangePassword", new Dictionary<string, string>
            { ["CurrentPassword"] = "Wrong123!", ["NewPassword"] = "Changed123A", ["ConfirmPassword"] = "Changed123A" });
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode); // форма қатемен қайта көрсетіледі

        var changed = await client.PostFormAsync("/Profile/ChangePassword", "/Profile/ChangePassword", new Dictionary<string, string>
            { ["CurrentPassword"] = TestUsers.Password, ["NewPassword"] = "Changed123A", ["ConfirmPassword"] = "Changed123A" });
        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Student")).StatusCode); // ағымдағы сессия жаңартылды

        await client.LogoutAsync();
        var fresh = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.OK, (await fresh.LoginAsync(email)).StatusCode); // ескі құпиясөз жарамсыз
        Assert.Equal(HttpStatusCode.Redirect, (await fresh.LoginAsync(email, "Changed123A")).StatusCode);
    }

    [Fact]
    public async Task Teacher_ReordersTopicsAndResources_EditsTopic_AndArchivesResource()
    {
        var teacherEmail = Unique("teacher");
        var teacher = await factory.CreateUserAsync(teacherEmail, Roles.Teacher);
        var ids = await SeedCourseAsync(teacher.Id);
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(teacherEmail);
        var manage = $"/Teacher/Content/Manage?courseId={ids.CourseId}";

        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync(manage, "/Teacher/Content/MoveTopic", new Dictionary<string, string> { ["id"] = ids.Topic2.ToString(), ["up"] = "true" })).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync(manage, "/Teacher/Content/MoveResource", new Dictionary<string, string> { ["id"] = ids.Resource1.ToString(), ["up"] = "false" })).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync($"/Teacher/Content/EditTopic/{ids.Topic1}", "/Teacher/Content/EditTopic", new Dictionary<string, string>
            { ["Id"] = ids.Topic1.ToString(), ["Title"] = "Өзгертілген тақырып", ["Description"] = "Жаңа сипаттама" })).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync(manage, "/Teacher/Content/SetResourceStatus", new Dictionary<string, string>
            { ["id"] = ids.Resource2.ToString(), ["status"] = nameof(PublicationStatus.Archived) })).StatusCode);

        await factory.WithDbAsync(async (ApplicationDbContext db) =>
        {
            var topics = await db.Topics.Where(x => x.CourseId == ids.CourseId).OrderBy(x => x.Order).ToListAsync();
            Assert.Equal([ids.Topic2, ids.Topic1], topics.Select(x => x.Id));
            Assert.Equal("Өзгертілген тақырып", topics[1].Title);
            var resources = await db.Resources.Where(x => x.TopicId == ids.Topic1).OrderBy(x => x.Order).ToListAsync();
            Assert.Equal([ids.Resource2, ids.Resource1], resources.Select(x => x.Id));
            Assert.Equal(PublicationStatus.Archived, resources[0].Status);
            return 0;
        });

        // Бөтен оқытушы бұл тақырыпты жылжыта алмайды.
        var otherEmail = Unique("other-teacher");
        await factory.CreateUserAsync(otherEmail, Roles.Teacher);
        var other = factory.CreateBrowserClient();
        await other.LoginOrFailAsync(otherEmail);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostFormAsync("/Teacher", "/Teacher/Content/MoveTopic", new Dictionary<string, string> { ["id"] = ids.Topic1.ToString(), ["up"] = "true" })).StatusCode);
    }

    [Fact]
    public async Task Teacher_EditsAndDeletesQuestionsInDraft_ButNotInPublishedTest()
    {
        var teacherEmail = Unique("teacher");
        var teacher = await factory.CreateUserAsync(teacherEmail, Roles.Teacher);
        var ids = await SeedCourseAsync(teacher.Id);
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(teacherEmail);
        var manage = $"/Teacher/Tests/Manage/{ids.TestId}";

        var edit = await client.PostFormAsync($"/Teacher/Tests/EditQuestion/{ids.Question1}", "/Teacher/Tests/EditQuestion", new List<KeyValuePair<string, string>>
        {
            new("Id", ids.Question1.ToString()), new("Text", "Жаңартылған сұрақ"), new("Type", nameof(QuestionType.SingleChoice)), new("Points", "2"),
            new("Options[0]", "A"), new("Options[1]", "B"), new("Options[2]", "C"), new("Options[3]", ""), new("CorrectOptionIndex", "2"), new("TrueFalseAnswer", "true")
        });
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync(manage, "/Teacher/Tests/DeleteQuestion", new Dictionary<string, string> { ["id"] = ids.Question2.ToString() })).StatusCode);

        await factory.WithDbAsync(async (ApplicationDbContext db) =>
        {
            var questions = await db.Questions.Include(x => x.Options).Where(x => x.TestId == ids.TestId).ToListAsync();
            var q = Assert.Single(questions);
            Assert.Equal("Жаңартылған сұрақ", q.Text);
            Assert.Equal(2, q.Points);
            Assert.Equal(3, q.Options.Count);
            Assert.Equal("C", q.Options.Single(o => o.IsCorrect).Text);
            return 0;
        });

        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync(manage, "/Teacher/Tests/Publish", new Dictionary<string, string> { ["id"] = ids.TestId.ToString() })).StatusCode);
        await client.PostFormAsync(manage, "/Teacher/Tests/DeleteQuestion", new Dictionary<string, string> { ["id"] = ids.Question1.ToString() });
        Assert.Equal(1, await factory.WithDbAsync(db => db.Questions.CountAsync(x => x.TestId == ids.TestId))); // жарияланған тестте өшірілмейді
    }

    [Fact]
    public async Task AssignmentEdit_CannotLowerMaxScoreBelowGivenGrade()
    {
        var teacherEmail = Unique("teacher");
        var teacher = await factory.CreateUserAsync(teacherEmail, Roles.Teacher);
        var student = await factory.CreateUserAsync(Unique("student"), Roles.Student);
        var ids = await SeedCourseAsync(teacher.Id);
        await factory.WithDbAsync(async (ApplicationDbContext db) =>
        {
            db.Submissions.Add(new Submission { AssignmentId = ids.AssignmentId, StudentId = student.Id, TextAnswer = "Жауап", Revision = 1, Status = SubmissionStatus.Graded, Score = 8, GradedById = teacher.Id, GradedAt = DateTime.UtcNow, SubmittedAt = DateTime.UtcNow });
            return await db.SaveChangesAsync();
        });
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(teacherEmail);
        var page = $"/Teacher/Assignments/Edit/{ids.AssignmentId}";
        Dictionary<string, string> Form(int max) => new() { ["Id"] = ids.AssignmentId.ToString(), ["Title"] = "Тапсырма", ["Description"] = "Сипаттама", ["MaxScore"] = max.ToString() };

        var rejected = await client.PostFormAsync(page, "/Teacher/Assignments/Edit", Form(5));
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        Assert.Contains("бұрын қойылған бағадан", await rejected.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync(page, "/Teacher/Assignments/Edit", Form(20))).StatusCode);
        Assert.Equal(20, await factory.WithDbAsync(db => db.Assignments.Where(x => x.Id == ids.AssignmentId).Select(x => x.MaxScore).SingleAsync()));
    }

    [Fact]
    public async Task Admin_ArchivesCourse_HidingItFromCatalog_AndUnlocksUser()
    {
        var adminEmail = Unique("admin");
        await factory.CreateUserAsync(adminEmail, Roles.Admin);
        var teacher = await factory.CreateUserAsync(Unique("teacher"), Roles.Teacher);
        var studentEmail = Unique("student");
        var student = await factory.CreateUserAsync(studentEmail, Roles.Student);
        var ids = await SeedCourseAsync(teacher.Id, PublicationStatus.Published);
        var admin = factory.CreateBrowserClient();
        await admin.LoginOrFailAsync(adminEmail);

        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/Courses/Details?slug={ids.Slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostFormAsync("/Admin/Courses", "/Admin/Courses/SetStatus", new Dictionary<string, string>
            { ["id"] = ids.CourseId.ToString(), ["status"] = nameof(PublicationStatus.Archived) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/Courses/Details?slug={ids.Slug}")).StatusCode);
        Assert.Equal(1, await factory.WithDbAsync(db => db.AnalyticsEvents.CountAsync(x => x.EventType == "CourseStatusChanged" && x.SourceId == ids.CourseId.ToString())));

        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostFormAsync("/Admin/Users", "/Admin/Users/SetLock", new Dictionary<string, string> { ["id"] = student.Id, ["locked"] = "true" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateBrowserClient().LoginAsync(studentEmail)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostFormAsync("/Admin/Users", "/Admin/Users/SetLock", new Dictionary<string, string> { ["id"] = student.Id, ["locked"] = "false" })).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowserClient().LoginAsync(studentEmail)).StatusCode);
    }

    [Fact]
    public async Task Catalog_FiltersSortsAndClampsPagination()
    {
        var teacher = await factory.CreateUserAsync(Unique("teacher"), Roles.Teacher);
        var marker = Guid.NewGuid().ToString("N")[..8];
        for (var i = 0; i < 3; i++) await SeedCourseAsync(teacher.Id, PublicationStatus.Published, $"Каталог {marker} {i}");
        await SeedCourseAsync(teacher.Id, PublicationStatus.Draft, $"Каталог {marker} draft");
        var client = factory.CreateClient();

        var html = await (await client.GetAsync($"/Courses?search={marker}&sort=title")).Content.ReadAsStringAsync();
        Assert.Contains($"Каталог {marker} 0", html);
        Assert.DoesNotContain($"Каталог {marker} draft", html);
        Assert.True(html.IndexOf($"Каталог {marker} 0", StringComparison.Ordinal) < html.IndexOf($"Каталог {marker} 2", StringComparison.Ordinal));

        var beyond = await client.GetAsync($"/Courses?search={marker}&page=999&sort=unknown");
        Assert.Equal(HttpStatusCode.OK, beyond.StatusCode);
        Assert.Contains($"Каталог {marker} 1", await beyond.Content.ReadAsStringAsync()); // бет нөмірі соңғы бетке қысылады

        Assert.DoesNotContain($"Каталог {marker}", await (await client.GetAsync($"/Courses?search={marker}&difficulty={nameof(CourseDifficulty.Advanced)}")).Content.ReadAsStringAsync());
    }

    private sealed record SeededIds(int CourseId, string Slug, int Topic1, int Topic2, int Resource1, int Resource2, int TestId, int Question1, int Question2, int AssignmentId);

    private Task<SeededIds> SeedCourseAsync(string teacherId, PublicationStatus status = PublicationStatus.Draft, string? title = null) => factory.WithDbAsync(async (ApplicationDbContext db) =>
    {
        var category = await db.CourseCategories.FirstOrDefaultAsync() ?? new CourseCategory { Name = "Тест санаты", Slug = "test-category" };
        var slug = $"course-{Guid.NewGuid():N}";
        var course = new Course
        {
            Title = title ?? $"Курс {slug}", Slug = slug, ShortDescription = "S", Description = "D", Category = category, TeacherId = teacherId,
            Status = status, Difficulty = CourseDifficulty.Beginner, PublishedAt = status == PublicationStatus.Published ? DateTime.UtcNow : null
        };
        var t1 = new Topic { Title = "Бірінші", Order = 1, Status = PublicationStatus.Published };
        var t2 = new Topic { Title = "Екінші", Order = 2, Status = PublicationStatus.Published };
        var r1 = new Resource { Title = "Сабақ 1", Order = 1, Content = "Мәтін", Status = PublicationStatus.Published };
        var r2 = new Resource { Title = "Сабақ 2", Order = 2, Content = "Мәтін", Status = PublicationStatus.Published };
        t1.Resources.Add(r1); t1.Resources.Add(r2);
        t2.Resources.Add(new Resource { Title = "Сабақ 3", Order = 1, Content = "Мәтін", Status = PublicationStatus.Published });
        course.Topics.Add(t1); course.Topics.Add(t2);
        var test = new Test { Title = "Тест", Status = PublicationStatus.Draft, PassingPercentage = 50, TimeLimitMinutes = 10 };
        var q1 = new Question { Text = "Сұрақ 1", Order = 1, Points = 1 };
        var q2 = new Question { Text = "Сұрақ 2", Order = 2, Points = 1 };
        foreach (var q in new[] { q1, q2 })
        {
            q.Options.Add(new AnswerOption { Text = "Иә", IsCorrect = true, Order = 1 });
            q.Options.Add(new AnswerOption { Text = "Жоқ", IsCorrect = false, Order = 2 });
            test.Questions.Add(q);
        }
        course.Tests.Add(test);
        var assignment = new Assignment { Title = "Тапсырма", Description = "D", MaxScore = 10, Status = AssignmentStatus.Published };
        course.Assignments.Add(assignment);
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        return new SeededIds(course.Id, slug, t1.Id, t2.Id, r1.Id, r2.Id, test.Id, q1.Id, q2.Id, assignment.Id);
    });
}
