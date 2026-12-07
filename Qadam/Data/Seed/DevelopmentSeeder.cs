using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data.Identity;
using Qadam.Data.Seed.Content;
using Qadam.Models.Assessment;
using Qadam.Models.Common;
using Qadam.Models.Gamification;
using Qadam.Models.Identity;
using Qadam.Models.Learning;
using Qadam.Options;

namespace Qadam.Data.Seed;

/// <summary>
/// Development демо деректері (курстар, сабақтар, тесттер, тапсырмалар және демо аккаунттар).
/// Идемпотентті: қайта іске қосылғанда ештеңе қайталанбайды. Production-да Program.cs оны шақырмайды.
/// </summary>
public sealed class DevelopmentSeeder(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    IdentityBootstrapper bootstrapper,
    IOptions<SeedOptions> options,
    IConfiguration configuration,
    ILogger<DevelopmentSeeder> logger)
{
    // Codex нұсқасындағы бастапқы slug (кириллица аралас) — бір реттік түзету үшін.
    private static readonly Dictionary<string, string> LegacySlugs = new() { ["sql-derekter-bazasy"] = "sql-derектер-bazasy" };

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (!options.Value.Enabled) return;
        await bootstrapper.EnsureRolesAsync();

        var teacher = await EnsureUserAsync(options.Value.TeacherEmail, "Qadam оқу редакторы", Roles.Teacher,
            options.Value.TeacherPassword ?? configuration["QADAM_SEED_TEACHER_PASSWORD"], "Development оқу контентінің иесі.");
        if (!string.IsNullOrWhiteSpace(options.Value.StudentPassword))
            await EnsureUserAsync(options.Value.StudentEmail, "Демо студент", Roles.Student, options.Value.StudentPassword, null);

        var category = await db.CourseCategories.SingleOrDefaultAsync(x => x.Slug == "programming", cancellationToken);
        if (category is null)
        {
            category = new CourseCategory { Name = "Бағдарламалау", Slug = "programming" };
            db.CourseCategories.Add(category);
            await db.SaveChangesAsync(cancellationToken);
        }
        if (!await db.CourseCategories.AnyAsync(x => x.Slug == "web", cancellationToken))
        {
            db.CourseCategories.Add(new CourseCategory { Name = "Веб-әзірлеу", Slug = "web" });
            db.CourseCategories.Add(new CourseCategory { Name = "Деректер базасы", Slug = "databases" });
            await db.SaveChangesAsync(cancellationToken);
        }

        var categories = await db.CourseCategories.ToDictionaryAsync(x => x.Slug, x => x.Id, cancellationToken);
        foreach (var seed in SeedCatalog.Courses)
            await SeedCourseAsync(seed, categories[CategorySlugFor(seed.Slug)], teacher.Id, cancellationToken);

        if (!await db.Achievements.AnyAsync(cancellationToken))
        {
            db.Achievements.AddRange(
                new Achievement { Code = "FIRST_COURSE", Name = "Алғашқы қадам", Description = "Бірінші курсқа тіркелу." },
                new Achievement { Code = "FIRST_TEST", Name = "Білім сынағы", Description = "Бірінші тестті аяқтау." });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static string CategorySlugFor(string courseSlug) => courseSlug switch
    {
        "html-css" or "javascript-negizderi" => "web",
        "sql-derekter-bazasy" => "databases",
        _ => "programming"
    };

    private async Task<ApplicationUser> EnsureUserAsync(string email, string fullName, string role, string? password, string? bio)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, FullName = fullName, EmailConfirmed = true, CreatedAt = DateTime.UtcNow };
            // Құпиясөз берілмесе, аккаунт құпиясөзсіз құрылады (кіру мүмкін емес) — тек контент иесі ретінде.
            IdentityBootstrapper.EnsureSucceeded(string.IsNullOrWhiteSpace(password) ? await users.CreateAsync(user) : await users.CreateAsync(user, password), $"{email} құру");
            db.UserProfiles.Add(new UserProfile { UserId = user.Id, Biography = bio });
            await db.SaveChangesAsync();
            logger.LogInformation("Development аккаунты құрылды: {Email} ({Role}), құпиясөз: {HasPassword}", email, role, string.IsNullOrWhiteSpace(password) ? "жоқ" : "конфигурациядан");
        }
        else if (!string.IsNullOrWhiteSpace(password) && !await users.HasPasswordAsync(user))
        {
            // Бұрын құпиясөзсіз құрылған аккаунтқа кейін құпиясөз конфигурацияланса — орнатамыз.
            IdentityBootstrapper.EnsureSucceeded(await users.AddPasswordAsync(user, password), $"{email} құпиясөзін орнату");
            logger.LogInformation("{Email} аккаунтына құпиясөз орнатылды.", email);
        }

        if (!await users.IsInRoleAsync(user, role))
            IdentityBootstrapper.EnsureSucceeded(await users.AddToRoleAsync(user, role), $"{email} → {role}");
        return user;
    }

    private async Task SeedCourseAsync(CourseSeed seed, int categoryId, string teacherId, CancellationToken cancellationToken)
    {
        var legacySlug = LegacySlugs.GetValueOrDefault(seed.Slug);
        var existing = await db.Courses
            .Include(x => x.Topics).ThenInclude(x => x.Resources)
            .Include(x => x.Tests).ThenInclude(x => x.Questions).ThenInclude(x => x.Options)
            .Include(x => x.Assignments)
            .SingleOrDefaultAsync(x => x.Slug == seed.Slug || (legacySlug != null && x.Slug == legacySlug), cancellationToken);
        if (existing is not null)
        {
            await UpgradeLegacyTemplateAsync(existing, seed, categoryId, teacherId, cancellationToken);
            return;
        }

        var course = new Course
        {
            Title = seed.Title, Slug = seed.Slug, ShortDescription = seed.Summary, Description = seed.Description,
            CategoryId = categoryId, TeacherId = teacherId, Difficulty = seed.Difficulty,
            Status = PublicationStatus.Published, PublishedAt = DateTime.UtcNow
        };
        for (var t = 0; t < seed.Topics.Length; t++)
        {
            var topicSeed = seed.Topics[t];
            var topic = new Topic { Title = topicSeed.Title, Description = topicSeed.Description, Order = t + 1, Status = PublicationStatus.Published };
            for (var r = 0; r < topicSeed.Lessons.Length; r++)
                topic.Resources.Add(NewResource(topicSeed.Lessons[r], r + 1));
            course.Topics.Add(topic);
        }
        foreach (var testSeed in seed.Tests)
        {
            var test = new Test { Title = testSeed.Title, Description = testSeed.Description, PassingPercentage = 70, TimeLimitMinutes = 20, Status = PublicationStatus.Published };
            AddQuestions(test, testSeed);
            course.Tests.Add(test);
        }
        course.Assignments.Add(NewAssignment(seed.Assignment));
        db.Courses.Add(course);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Codex алғашқы нұсқасы жасаған шаблонды контентті (бірдей мәтін, мағынасыз сұрақтар) сапалы контентпен бір рет ауыстырады.
    /// Тек seed-тің өз курсында, мәтін бастапқы шаблонмен сәйкес келсе және тестте әрекет болмаса ғана өзгертеді.
    /// Оқытушы қолмен өзгерткен контент қозғалмайды. Қайта іске қосқанда ештеңе өзгермейді (идемпотентті).
    /// </summary>
    private async Task UpgradeLegacyTemplateAsync(Course course, CourseSeed seed, int categoryId, string teacherId, CancellationToken cancellationToken)
    {
        if (course.TeacherId != teacherId) return;
        var changed = false;
        if (course.Description.Contains("курсы теорияны қысқа түсіндірмелер, код мысалдары және практикалық тапсырмалар арқылы меңгертеді", StringComparison.Ordinal))
        {
            course.Slug = seed.Slug; course.Title = seed.Title; course.ShortDescription = seed.Summary; course.Description = seed.Description;
            course.Difficulty = seed.Difficulty; course.CategoryId = categoryId; changed = true;
        }

        foreach (var topic in course.Topics)
        {
            var topicSeed = topic.Order >= 1 && topic.Order <= seed.Topics.Length ? seed.Topics[topic.Order - 1] : null;
            if (topicSeed is null) continue;
            if (topic.Description is not null && topic.Description.EndsWith(" бойынша негізгі ұғымдар.", StringComparison.Ordinal))
            {
                topic.Title = topicSeed.Title; topic.Description = topicSeed.Description; changed = true;
            }
            foreach (var resource in topic.Resources)
            {
                var lesson = resource.Order >= 1 && resource.Order <= topicSeed.Lessons.Length ? topicSeed.Lessons[resource.Order - 1] : null;
                if (lesson is null || resource.Content is null || !resource.Content.Contains("Бұл сабақта ұғымның мақсаты, қолданылуы және жиі кездесетін қателер қарастырылады", StringComparison.Ordinal)) continue;
                resource.Title = lesson.Title; resource.Type = lesson.Type; resource.Content = Normalize(lesson.Content); changed = true;
            }
        }

        var legacyTests = course.Tests.Where(x => x.Description == "Негізгі терминдерді тексеретін 5 сұрақ.").OrderBy(x => x.Id).ToList();
        for (var i = 0; i < legacyTests.Count && i < seed.Tests.Length; i++)
        {
            var test = legacyTests[i];
            if (await db.TestAttempts.AnyAsync(x => x.TestId == test.Id, cancellationToken)) continue;
            test.Title = seed.Tests[i].Title; test.Description = seed.Tests[i].Description;
            db.AnswerOptions.RemoveRange(test.Questions.SelectMany(x => x.Options));
            db.Questions.RemoveRange(test.Questions);
            await db.SaveChangesAsync(cancellationToken);
            test.Questions.Clear();
            AddQuestions(test, seed.Tests[i]);
            changed = true;
        }

        foreach (var assignment in course.Assignments.Where(x => x.Description == "Курстағы негізгі ұғымдарды қолданып шағын практикалық шешім дайындаңыз."))
        {
            assignment.Title = seed.Assignment.Title; assignment.Description = seed.Assignment.Description;
            assignment.Instructions = Normalize(seed.Assignment.Instructions); assignment.MaxScore = seed.Assignment.MaxScore; changed = true;
        }

        if (changed)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Шаблонды seed контенті жаңартылды: {Course}", seed.Title);
        }
    }

    private static Resource NewResource(LessonSeed lesson, int order) => new()
    {
        Title = lesson.Title, Type = lesson.Type, Content = Normalize(lesson.Content), Order = order, IsRequired = true, Status = PublicationStatus.Published
    };

    private static Assignment NewAssignment(AssignmentSeed seed) => new()
    {
        Title = seed.Title, Description = seed.Description, Instructions = Normalize(seed.Instructions), MaxScore = seed.MaxScore,
        DueDate = DateTime.UtcNow.AddDays(60), Status = AssignmentStatus.Published
    };

    private static void AddQuestions(Test test, TestSeed seed)
    {
        for (var q = 0; q < seed.Questions.Length; q++)
        {
            var questionSeed = seed.Questions[q];
            var question = new Question { Text = questionSeed.Text, Explanation = questionSeed.Explanation, Type = questionSeed.Type, Points = 1, Order = q + 1 };
            for (var o = 0; o < questionSeed.Options.Length; o++)
                question.Options.Add(new AnswerOption { Text = questionSeed.Options[o], IsCorrect = o == questionSeed.CorrectIndex, Order = o + 1 });
            test.Questions.Add(question);
        }
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n").Trim();
}
