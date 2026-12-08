using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Identity;
using Qadam.Models.Learning;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>Нақты HTTP pipeline арқылы authentication, authorization, IDOR, CSRF, open redirect және session тексерулері.</summary>
public sealed class SecurityIntegrationTests(QadamWebFactory factory) : IClassFixture<QadamWebFactory>
{
    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}@test.local";

    [Fact]
    public async Task InvalidLogin_ShowsGenericError_AndDoesNotAuthenticate()
    {
        var email = Unique("student");
        await factory.CreateUserAsync(email, Roles.Student);
        var client = factory.CreateBrowserClient();
        var response = await client.LoginAsync(email, "WrongPass1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Email немесе құпиясөз қате.", await response.Content.ReadAsStringAsync());
        var unknown = await client.LoginAsync(Unique("nobody"), "WrongPass1");
        Assert.Contains("Email немесе құпиясөз қате.", await unknown.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Student/Dashboard")).StatusCode);
    }

    [Fact]
    public async Task RepeatedFailedLogins_LockTheAccount()
    {
        var email = Unique("lock");
        await factory.CreateUserAsync(email, Roles.Student);
        var client = factory.CreateBrowserClient();
        for (var i = 0; i < 5; i++) await client.LoginAsync(email, "WrongPass1");
        var response = await client.LoginAsync(email); // дұрыс құпиясөз
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("уақытша бұғатталды", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PublicRegistration_IgnoresRoleFields_PrivilegeEscalationIsImpossible()
    {
        var client = factory.CreateBrowserClient();
        var email = Unique("escalate");
        var response = await client.PostFormAsync("/Account/Register", "/Account/Register", new Dictionary<string, string>
        {
            ["FullName"] = "Hacker", ["Email"] = email, ["Password"] = TestUsers.Password, ["ConfirmPassword"] = TestUsers.Password,
            ["Role"] = Roles.Admin, ["Roles"] = Roles.Teacher, ["IsActive"] = "true", ["EmailConfirmed"] = "true"
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Equal([Roles.Student], await users.GetRolesAsync((await users.FindByEmailAsync(email))!));
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Admin/Dashboard")).StatusCode);
        Assert.Contains("/Account/AccessDenied", (await client.GetAsync("/Teacher/Dashboard")).Location());
    }

    [Theory]
    [InlineData("https://evil.example/phish")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    public async Task Login_DoesNotFollowExternalReturnUrl(string returnUrl)
    {
        var email = Unique("redirect");
        await factory.CreateUserAsync(email, Roles.Student);
        var client = factory.CreateBrowserClient();
        var response = await client.PostFormAsync("/Account/Login", "/Account/Login", new Dictionary<string, string> { ["Email"] = email, ["Password"] = TestUsers.Password, ["ReturnUrl"] = returnUrl });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Student", response.Location());
    }

    [Fact]
    public async Task Login_FollowsLocalReturnUrl()
    {
        var email = Unique("local");
        await factory.CreateUserAsync(email, Roles.Student);
        var client = factory.CreateBrowserClient();
        var response = await client.PostFormAsync("/Account/Login", "/Account/Login", new Dictionary<string, string> { ["Email"] = email, ["Password"] = TestUsers.Password, ["ReturnUrl"] = "/Profile" });
        Assert.Equal("/Profile", response.Location());
    }

    [Fact]
    public async Task Teacher_CannotManageAnotherTeachersCourse()
    {
        var ownerEmail = Unique("owner"); var otherEmail = Unique("other");
        var owner = await factory.CreateUserAsync(ownerEmail, Roles.Teacher);
        await factory.CreateUserAsync(otherEmail, Roles.Teacher);
        var course = await SeedCourseAsync(owner.Id, PublicationStatus.Draft);
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(otherEmail);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Teacher/Content/Manage?courseId={course.CourseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Teacher/Courses/Edit/{course.CourseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Teacher/Tests/Manage/{course.TestId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Teacher/Assignments/Submissions/{course.AssignmentId}")).StatusCode);
        var publish = await client.PostFormAsync("/Teacher/Courses", "/Teacher/Courses/Publish", new Dictionary<string, string> { ["id"] = course.CourseId.ToString() });
        Assert.Equal(HttpStatusCode.NotFound, publish.StatusCode);
        var addTopic = await client.PostFormAsync("/Teacher/Courses", "/Teacher/Content/AddTopic", new Dictionary<string, string> { ["courseId"] = course.CourseId.ToString(), ["Title"] = "Hijack" });
        Assert.Equal(HttpStatusCode.NotFound, addTopic.StatusCode);
        Assert.Equal(PublicationStatus.Draft, await factory.WithDbAsync(db => db.Courses.Where(x => x.Id == course.CourseId).Select(x => x.Status).SingleAsync()));
        Assert.Equal(1, await factory.WithDbAsync(db => db.Topics.CountAsync(x => x.CourseId == course.CourseId)));
    }

    [Fact]
    public async Task Student_CannotOpenDraftOrArchivedContentById()
    {
        var teacher = await factory.CreateUserAsync(Unique("t"), Roles.Teacher);
        var draft = await SeedCourseAsync(teacher.Id, PublicationStatus.Draft);
        var published = await SeedCourseAsync(teacher.Id, PublicationStatus.Published);
        var studentEmail = Unique("s");
        var student = await factory.CreateUserAsync(studentEmail, Roles.Student);
        await factory.WithDbAsync(async db =>
        {
            db.Enrollments.Add(new Enrollment { CourseId = draft.CourseId, StudentId = student.Id });
            db.Enrollments.Add(new Enrollment { CourseId = published.CourseId, StudentId = student.Id });
            var resource = await db.Resources.SingleAsync(x => x.Id == published.ResourceId);
            resource.Status = PublicationStatus.Archived;
            return await db.SaveChangesAsync();
        });
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(studentEmail);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Courses/Details?slug={draft.Slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Student/Learning/Course/{draft.CourseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Student/Learning/Resource/{draft.ResourceId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Student/Assignments/Details/{draft.AssignmentId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Student/Learning/Resource/{published.ResourceId}")).StatusCode);
        var complete = await client.PostFormAsync($"/Student/Learning/Course/{published.CourseId}", "/Student/Learning/Complete", new Dictionary<string, string> { ["id"] = published.ResourceId.ToString() });
        Assert.Equal(HttpStatusCode.NotFound, complete.StatusCode);
        var start = await client.PostFormAsync($"/Student/Learning/Course/{published.CourseId}", "/Student/Tests/Start", new Dictionary<string, string> { ["id"] = draft.TestId.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal(0, await factory.WithDbAsync(db => db.TestAttempts.CountAsync(x => x.StudentId == student.Id)));
    }

    [Fact]
    public async Task Students_AreIsolatedFromEachOthersData()
    {
        var teacher = await factory.CreateUserAsync(Unique("t"), Roles.Teacher);
        var course = await SeedCourseAsync(teacher.Id, PublicationStatus.Published);
        var aliceEmail = Unique("alice"); var bobEmail = Unique("bob");
        var alice = await factory.CreateUserAsync(aliceEmail, Roles.Student, fullName: "Alice Private");
        await factory.CreateUserAsync(bobEmail, Roles.Student);
        var attemptId = await factory.WithDbAsync(async db =>
        {
            db.Enrollments.Add(new Enrollment { CourseId = course.CourseId, StudentId = alice.Id });
            await db.SaveChangesAsync();
            var attempt = await new Qadam.Services.Implementations.TestService(db, new Qadam.Services.Implementations.AnalyticsService(db)).StartAsync(course.TestId, alice.Id);
            await new Qadam.Services.Implementations.TestService(db, new Qadam.Services.Implementations.AnalyticsService(db)).SubmitAsync(attempt.PublicId, alice.Id, new Dictionary<int, int?>());
            db.Submissions.Add(new Submission { AssignmentId = course.AssignmentId, StudentId = alice.Id, TextAnswer = "Alice secret answer" });
            await db.SaveChangesAsync();
            return attempt.PublicId;
        });

        var bob = factory.CreateBrowserClient();
        await bob.LoginOrFailAsync(bobEmail);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/Student/Tests/Result/{attemptId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/Student/Tests/Take/{attemptId}")).StatusCode);
        Assert.Contains("/Account/AccessDenied", (await bob.GetAsync($"/Student/Assignments/Details/{course.AssignmentId}")).Location());
        var history = await (await bob.GetAsync("/Student/Tests/History")).Content.ReadAsStringAsync();
        var dashboard = await (await bob.GetAsync("/Student/Dashboard")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(course.TestTitle, history);
        Assert.DoesNotContain("Alice", dashboard);
        var submit = await bob.PostFormAsync("/Student/Dashboard", "/Student/Tests/Submit", new Dictionary<string, string> { ["attemptId"] = attemptId.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, submit.StatusCode);
        Assert.Equal(1, await factory.WithDbAsync(db => db.TestAttempts.CountAsync(x => x.StudentId == alice.Id && x.IsCompleted)));
    }

    [Fact]
    public async Task AdminArea_IsRestricted_AndAdminCanCreateTeacher()
    {
        var studentEmail = Unique("s"); var adminEmail = Unique("admin");
        await factory.CreateUserAsync(studentEmail, Roles.Student);
        await factory.CreateUserAsync(adminEmail, Roles.Admin);
        var student = factory.CreateBrowserClient();
        await student.LoginOrFailAsync(studentEmail);
        Assert.Contains("/Account/AccessDenied", (await student.GetAsync("/Admin/Users")).Location());
        Assert.Contains("/Account/AccessDenied", (await student.GetAsync("/Admin/Users/CreateTeacher")).Location());

        var admin = factory.CreateBrowserClient();
        await admin.LoginOrFailAsync(adminEmail);
        var teacherEmail = Unique("new-teacher");
        var created = await admin.PostFormAsync("/Admin/Users/CreateTeacher", "/Admin/Users/CreateTeacher", new Dictionary<string, string>
        {
            ["FullName"] = "Жаңа Оқытушы", ["Email"] = teacherEmail, ["Password"] = TestUsers.Password
        });
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Equal([Roles.Teacher], await users.GetRolesAsync((await users.FindByEmailAsync(teacherEmail))!));
        var duplicate = await admin.PostFormAsync("/Admin/Users/CreateTeacher", "/Admin/Users/CreateTeacher", new Dictionary<string, string>
        {
            ["FullName"] = "Қайталау", ["Email"] = teacherEmail, ["Password"] = TestUsers.Password
        });
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Contains("бұрын тіркелген", await duplicate.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task BlockedUser_ActiveSessionIsInvalidated_AndCannotLogIn()
    {
        var studentEmail = Unique("blocked"); var adminEmail = Unique("admin");
        var student = await factory.CreateUserAsync(studentEmail, Roles.Student);
        await factory.CreateUserAsync(adminEmail, Roles.Admin);
        var studentClient = factory.CreateBrowserClient();
        await studentClient.LoginOrFailAsync(studentEmail);
        Assert.Equal(HttpStatusCode.OK, (await studentClient.GetAsync("/Student/Dashboard")).StatusCode);

        var admin = factory.CreateBrowserClient();
        await admin.LoginOrFailAsync(adminEmail);
        var lockResponse = await admin.PostFormAsync("/Admin/Users", "/Admin/Users/SetLock", new Dictionary<string, string> { ["id"] = student.Id, ["locked"] = "true" });
        Assert.Equal(HttpStatusCode.Redirect, lockResponse.StatusCode);

        var after = await studentClient.GetAsync("/Student/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, after.StatusCode);
        Assert.Contains("/Account/Login", after.Location());
        var relogin = await factory.CreateBrowserClient().LoginAsync(studentEmail);
        Assert.Equal(HttpStatusCode.OK, relogin.StatusCode);

        await admin.PostFormAsync("/Admin/Users", "/Admin/Users/SetLock", new Dictionary<string, string> { ["id"] = student.Id, ["locked"] = "false" });
        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowserClient().LoginAsync(studentEmail)).StatusCode);
    }

    [Fact]
    public async Task AuthenticatedPostWithoutAntiforgeryToken_IsRejected()
    {
        var email = Unique("csrf");
        await factory.CreateUserAsync(email, Roles.Student);
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(email);
        var response = await client.PostAsync("/Profile", new FormUrlEncodedContent(new Dictionary<string, string> { ["FullName"] = "CSRF changed" }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var logout = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, logout.StatusCode);
        using var scope = factory.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email);
        Assert.NotEqual("CSRF changed", user!.FullName);
    }

    [Fact]
    public async Task SecurityHeaders_ArePresent_OnPagesErrorsAndStaticFiles()
    {
        var client = factory.CreateBrowserClient();
        foreach (var path in new[] { "/", "/Account/Login", "/does-not-exist", "/css/components.css" })
        {
            var response = await client.GetAsync(path);
            Assert.True(response.Headers.Contains("Content-Security-Policy"), path);
            Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
            Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        }
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/does-not-exist")).StatusCode);
    }

    [Fact]
    public async Task ExpectedBusinessErrors_DoNotBecomeHttp500()
    {
        var teacherEmail = Unique("t"); var studentEmail = Unique("s");
        var teacher = await factory.CreateUserAsync(teacherEmail, Roles.Teacher);
        var student = await factory.CreateUserAsync(studentEmail, Roles.Student);
        var course = await SeedCourseAsync(teacher.Id, PublicationStatus.Published);
        var submissionId = await factory.WithDbAsync(async db =>
        {
            db.Enrollments.Add(new Enrollment { CourseId = course.CourseId, StudentId = student.Id });
            var s = new Submission { AssignmentId = course.AssignmentId, StudentId = student.Id, TextAnswer = "x" };
            db.Submissions.Add(s);
            await db.SaveChangesAsync();
            return s.Id;
        });

        var t = factory.CreateBrowserClient();
        await t.LoginOrFailAsync(teacherEmail);
        var grade = await t.PostFormAsync($"/Teacher/Assignments/Submissions/{course.AssignmentId}", "/Teacher/Assignments/Grade",
            new Dictionary<string, string> { ["SubmissionId"] = submissionId.ToString(), ["Score"] = "5000" });
        Assert.Equal(HttpStatusCode.Redirect, grade.StatusCode);
        var invalidEnum = await t.PostFormAsync($"/Teacher/Content/Manage?courseId={course.CourseId}", "/Teacher/Content/AddResource",
            new Dictionary<string, string> { ["TopicId"] = course.TopicId.ToString(), ["Title"] = "X", ["Type"] = "999", ["ExternalUrl"] = "javascript:alert(1)" });
        Assert.Equal(HttpStatusCode.Redirect, invalidEnum.StatusCode);
        var badUrl = await t.PostFormAsync($"/Teacher/Content/Manage?courseId={course.CourseId}", "/Teacher/Content/AddResource",
            new Dictionary<string, string> { ["TopicId"] = course.TopicId.ToString(), ["Title"] = "X", ["Type"] = nameof(ResourceType.ExternalLink), ["ExternalUrl"] = "javascript:alert(1)" });
        Assert.Equal(HttpStatusCode.Redirect, badUrl.StatusCode);
        var badCategory = await t.PostFormAsync("/Teacher/Courses/Create", "/Teacher/Courses/Create", new Dictionary<string, string>
        {
            ["Title"] = "Курс", ["ShortDescription"] = "S", ["Description"] = "D", ["CategoryId"] = "99999", ["Difficulty"] = "Beginner"
        });
        Assert.Equal(HttpStatusCode.OK, badCategory.StatusCode);
        Assert.Contains("Санат табылмады", await badCategory.Content.ReadAsStringAsync());
        Assert.Null(await factory.WithDbAsync(db => db.Submissions.Where(x => x.Id == submissionId).Select(x => x.Score).SingleAsync()));
        Assert.Equal(1, await factory.WithDbAsync(db => db.Resources.CountAsync(x => x.TopicId == course.TopicId)));

        var s = factory.CreateBrowserClient();
        await s.LoginOrFailAsync(studentEmail);
        var start = await s.PostFormAsync($"/Student/Learning/Course/{course.CourseId}", "/Student/Tests/Start", new Dictionary<string, string> { ["id"] = course.TestId.ToString() });
        var takeUrl = start.Location()!;
        var attemptId = takeUrl.Split('/').Last();
        var badAnswer = await s.PostFormAsync(takeUrl, "/Student/Tests/Submit", new List<KeyValuePair<string, string>> { new("attemptId", attemptId), new($"answers[{int.MaxValue}]", "1") });
        Assert.Equal(HttpStatusCode.Redirect, badAnswer.StatusCode);
        var badSubmission = await s.PostFormAsync($"/Student/Assignments/Details/{course.AssignmentId}", "/Student/Assignments/Submit",
            new Dictionary<string, string> { ["AssignmentId"] = course.AssignmentId.ToString(), ["RepositoryUrl"] = "not a url" });
        Assert.Equal(HttpStatusCode.Redirect, badSubmission.StatusCode);
    }

    internal sealed record SeededCourse(int CourseId, string Slug, int TopicId, int ResourceId, int TestId, string TestTitle, int AssignmentId);

    /// <summary>DB-ға тікелей курс (тақырып, материал, тест, тапсырма) қосады.</summary>
    private async Task<SeededCourse> SeedCourseAsync(string teacherId, PublicationStatus status) => await factory.WithDbAsync(async (ApplicationDbContext db) =>
    {
        var category = await db.CourseCategories.FirstOrDefaultAsync() ?? new CourseCategory { Name = "Тест санаты", Slug = "test-category" };
        var slug = $"course-{Guid.NewGuid():N}";
        var course = new Course { Title = $"Курс {slug}", Slug = slug, ShortDescription = "S", Description = "D", Category = category, TeacherId = teacherId, Status = status, PublishedAt = DateTime.UtcNow };
        var topic = new Topic { Title = "Тақырып", Order = 1, Status = PublicationStatus.Published };
        var resource = new Resource { Title = "Сабақ", Order = 1, Content = "## Түсіндірме\nМәтін", Status = PublicationStatus.Published };
        topic.Resources.Add(resource); course.Topics.Add(topic);
        var test = new Test { Title = $"Тест {slug}", Status = PublicationStatus.Published, PassingPercentage = 50, TimeLimitMinutes = 10 };
        var q = new Question { Text = "Сұрақ", Order = 1, Points = 1 };
        q.Options.Add(new AnswerOption { Text = "Иә", IsCorrect = true, Order = 1 });
        q.Options.Add(new AnswerOption { Text = "Жоқ", IsCorrect = false, Order = 2 });
        test.Questions.Add(q); course.Tests.Add(test);
        var assignment = new Assignment { Title = "Тапсырма", Description = "D", MaxScore = 10, Status = AssignmentStatus.Published };
        course.Assignments.Add(assignment);
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        return new SeededCourse(course.Id, slug, topic.Id, resource.Id, test.Id, test.Title, assignment.Id);
    });
}
