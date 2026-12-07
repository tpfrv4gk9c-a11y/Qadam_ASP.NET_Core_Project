using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Qadam.Data.Identity;
using Qadam.Models.Common;
using Qadam.Models.Learning;
using Qadam.Services.Gamification;
using Qadam.Tests.Infrastructure;

namespace Qadam.Tests;

/// <summary>Phase 02 беттері нақты HTTP pipeline арқылы: рөлдер, IDOR, CSRF, CSV, жарамсыз сүзгілер, бір реттік хабарлама.</summary>
public sealed class Phase02IntegrationTests(QadamWebFactory factory) : IClassFixture<QadamWebFactory>
{
    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}@test.local";

    private async Task<(string TeacherEmail, string StudentEmail, string StudentId, int CourseId, int ResourceId)> SeedCourseAsync(string title)
    {
        var teacherEmail = Unique("t");
        var studentEmail = Unique("s");
        var teacher = await factory.CreateUserAsync(teacherEmail, Roles.Teacher, fullName: "Оқытушы " + title);
        var student = await factory.CreateUserAsync(studentEmail, Roles.Student, fullName: "Студент " + title);
        var (courseId, resourceId) = await factory.WithDbAsync(async db =>
        {
            await AchievementCatalog.SyncAsync(db);
            var category = await db.CourseCategories.FirstOrDefaultAsync() ?? db.CourseCategories.Add(new CourseCategory { Name = "C", Slug = "c" }).Entity;
            var course = new Course { Title = title, Slug = "slug-" + Guid.NewGuid().ToString("N"), ShortDescription = "S", Description = "D", TeacherId = teacher.Id, Category = category, Status = PublicationStatus.Published };
            var resource = new Resource { Title = "Сабақ", Order = 1, Type = ResourceType.TextLesson, Content = "C", Status = PublicationStatus.Published };
            course.Topics.Add(new Topic { Title = "T", Order = 1, Status = PublicationStatus.Published, Resources = { resource } });
            db.Courses.Add(course);
            db.UserProfiles.Add(new Qadam.Models.Identity.UserProfile { UserId = student.Id });
            await db.SaveChangesAsync();
            db.Enrollments.Add(new Enrollment { CourseId = course.Id, StudentId = student.Id });
            await db.SaveChangesAsync();
            return (course.Id, resource.Id);
        });
        return (teacherEmail, studentEmail, student.Id, courseId, resourceId);
    }

    [Fact]
    public async Task StudentGamificationPages_Render_AndLessonCompletionAwardsXpThroughHttp()
    {
        var seed = await SeedCourseAsync("Gamification курсы");
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(seed.StudentEmail);

        var complete = await client.PostFormAsync($"/Student/Learning/Resource/{seed.ResourceId}", "/Student/Learning/Complete", new Dictionary<string, string> { ["id"] = seed.ResourceId.ToString() });
        Assert.True(complete.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.OK, complete.StatusCode.ToString());
        // Қайталанған POST (refresh/double click) XP-ті қайталамайды.
        await client.PostFormAsync($"/Student/Learning/Resource/{seed.ResourceId}", "/Student/Learning/Complete", new Dictionary<string, string> { ["id"] = seed.ResourceId.ToString() });
        Assert.Equal(60, await factory.WithDbAsync(db => db.XpEvents.Where(x => x.UserId == seed.StudentId).SumAsync(x => x.Points)));

        foreach (var path in new[] { "/Student", "/Student/Gamification/Achievements", "/Student/Gamification/History", "/Student/Gamification/Leaderboard",
                     "/Student/Gamification/Leaderboard?scope=week", $"/Student/Gamification/Leaderboard?scope=course&courseId={seed.CourseId}", "/Profile",
                     "/Student/Gamification/History?type=test&from=2026-13-45&to=abc&page=-5", "/Student/Gamification/History?from=2030-01-01&to=2020-01-01" })
        {
            var response = await client.GetAsync(path);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path} → {response.StatusCode}");
        }
        var history = await (await client.GetAsync("/Student/Gamification/History")).Content.ReadAsStringAsync();
        Assert.Contains("+10", history);
        Assert.Contains("+50", history);
        var dashboard = await (await client.GetAsync("/Student")).Content.ReadAsStringAsync();
        Assert.Contains("60 XP", dashboard);
    }

    [Fact]
    public async Task AchievementToast_IsShownOnce()
    {
        var seed = await SeedCourseAsync("Toast курсы");
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(seed.StudentEmail);
        await client.PostFormAsync($"/Student/Learning/Resource/{seed.ResourceId}", "/Student/Learning/Complete", new Dictionary<string, string> { ["id"] = seed.ResourceId.ToString() });

        var first = await (await client.GetAsync("/Student/Assignments")).Content.ReadAsStringAsync();
        Assert.Contains("Жаңа жетістік: Алғашқы қадам", first);
        var second = await (await client.GetAsync("/Student/Assignments")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Жаңа жетістік", second);
    }

    [Fact]
    public async Task LeaderboardPreference_RequiresCsrf_AndIgnoresOverpostedFields()
    {
        var seed = await SeedCourseAsync("Рейтинг курсы");
        var client = factory.CreateBrowserClient();
        await client.LoginOrFailAsync(seed.StudentEmail);

        var noToken = await client.PostAsync("/Student/Gamification/LeaderboardPreference", new FormUrlEncodedContent(new Dictionary<string, string> { ["optIn"] = "true" }));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);

        var ok = await client.PostFormAsync("/Student/Gamification/Leaderboard", "/Student/Gamification/LeaderboardPreference", new Dictionary<string, string>
        {
            ["optIn"] = "true", ["alias"] = "Жұлдыз", ["UserId"] = "someone-else", ["AcknowledgedLevel"] = "99", ["Points"] = "100000"
        });
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        var profile = await factory.WithDbAsync(db => db.UserProfiles.AsNoTracking().SingleAsync(x => x.UserId == seed.StudentId));
        Assert.True(profile.LeaderboardOptIn);
        Assert.Equal("Жұлдыз", profile.LeaderboardAlias);
        Assert.Equal(1, profile.AcknowledgedLevel);
        Assert.Equal(0, await factory.WithDbAsync(db => db.XpEvents.CountAsync(x => x.UserId == seed.StudentId)));
    }

    [Fact]
    public async Task TeacherReports_RenderForOwnCourses_404ForForeign_AndExportSafeCsv()
    {
        var own = await SeedCourseAsync("Менің курсым");
        var foreign = await SeedCourseAsync("Бөтен курс");
        // Студент атауында формула — CSV-де мәтінге айналуы керек.
        await factory.WithDbAsync(async db =>
        {
            var s = await db.Users.SingleAsync(x => x.Id == own.StudentId);
            s.FullName = "=cmd|' /C calc'!A0";
            return await db.SaveChangesAsync();
        });
        var teacher = factory.CreateBrowserClient();
        await teacher.LoginOrFailAsync(own.TeacherEmail);

        foreach (var action in new[] { "", "/Progress", "/Tests", "/Activity", "/Xp" })
        {
            var page = await teacher.GetAsync($"/Teacher/Reports{action}?CourseId={own.CourseId}&Status=bogus&Sort=x&Page=-1&From=2026-02-30&Search=%3Cscript%3E");
            Assert.True(page.StatusCode == HttpStatusCode.OK, $"{action} → {page.StatusCode}");
            var html = await page.Content.ReadAsStringAsync();
            Assert.DoesNotContain("<script>", html.Replace("<script src=", ""));
            Assert.DoesNotContain("Бөтен курс", html);

            Assert.Equal(HttpStatusCode.NotFound, (await teacher.GetAsync($"/Teacher/Reports{action}?CourseId={foreign.CourseId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await teacher.GetAsync($"/Teacher/Reports{action}?CourseId={foreign.CourseId}&format=csv")).StatusCode);
        }

        var csv = await teacher.GetAsync($"/Teacher/Reports/Progress?CourseId={own.CourseId}&format=csv");
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
        var bytes = await csv.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes[3..]);
        Assert.Contains("'=cmd", text);
        Assert.DoesNotContain("@test.local", text); // email экспортталмайды
        Assert.DoesNotContain("Бөтен курс", text);
        Assert.Equal(HttpStatusCode.OK, (await teacher.GetAsync("/Teacher")).StatusCode);
    }

    [Fact]
    public async Task ReportsAndLedgerPages_AreRoleProtected()
    {
        var seed = await SeedCourseAsync("Рөлдер курсы");
        var student = factory.CreateBrowserClient();
        await student.LoginOrFailAsync(seed.StudentEmail);
        Assert.Contains("/Account/AccessDenied", (await student.GetAsync("/Teacher/Reports")).Location());
        Assert.Contains("/Account/AccessDenied", (await student.GetAsync("/Admin/Gamification")).Location());

        var teacher = factory.CreateBrowserClient();
        await teacher.LoginOrFailAsync(seed.TeacherEmail);
        Assert.Contains("/Account/AccessDenied", (await teacher.GetAsync("/Student/Gamification/Achievements")).Location());
        Assert.Contains("/Account/AccessDenied", (await teacher.GetAsync("/Admin/Gamification")).Location());

        var anonymous = factory.CreateBrowserClient();
        Assert.Contains("/Account/Login", (await anonymous.GetAsync("/Student/Gamification/Leaderboard")).Location());
    }

    [Fact]
    public async Task Admin_SeesReadOnlyIntegrity_AndReconcileIsIdempotent()
    {
        var seed = await SeedCourseAsync("Admin курсы");
        await factory.WithDbAsync(async db =>
        {
            db.ResourceProgress.Add(new ResourceProgress { ResourceId = seed.ResourceId, StudentId = seed.StudentId, CompletedAt = DateTime.UtcNow.AddMinutes(-5) });
            return await db.SaveChangesAsync(); // XP-сіз тарихи прогресс
        });
        var adminEmail = Unique("admin");
        await factory.CreateUserAsync(adminEmail, Roles.Admin);
        var admin = factory.CreateBrowserClient();
        await admin.LoginOrFailAsync(adminEmail);

        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/Admin")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/Admin/Gamification")).StatusCode);
        var noToken = await admin.PostAsync("/Admin/Gamification/Reconcile", new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);

        var first = await admin.PostFormAsync("/Admin/Gamification", "/Admin/Gamification/Reconcile", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        var count = await factory.WithDbAsync(db => db.XpEvents.CountAsync(x => x.UserId == seed.StudentId && x.RuleCode == XpRuleCodes.ResourceCompleted));
        Assert.Equal(1, count);
        await admin.PostFormAsync("/Admin/Gamification", "/Admin/Gamification/Reconcile", new Dictionary<string, string>());
        Assert.Equal(1, await factory.WithDbAsync(db => db.XpEvents.CountAsync(x => x.UserId == seed.StudentId && x.RuleCode == XpRuleCodes.ResourceCompleted)));
    }
}
