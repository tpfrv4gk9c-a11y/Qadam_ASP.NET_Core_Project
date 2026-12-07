using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qadam.Data;
using Qadam.Data.Identity;
using Qadam.Data.Seed;
using Qadam.Infrastructure;
using Qadam.Models.Identity;
using Qadam.Options;
using Qadam.Services.AI;
using Qadam.Services.AI.Context;
using Qadam.Services.AI.ErrorAnalysis;
using Qadam.Services.AI.Providers;
using Qadam.Services.AI.Recommendations;
using Qadam.Services.AI.StudyPlans;
using Qadam.Services.AI.Tutor;
using Qadam.Services.AI.Usage;
using Qadam.Services.Analytics;
using Qadam.Services.Gamification;
using Qadam.Services.Implementations;
using Qadam.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);
// Қазақ (кирилл) мәтінін &#x...; entity-ге айналдырмай шығару. Арнайы HTML таңбалары (< > & " ') бәрібір кодталады.
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(options =>
    options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<BusinessExceptionFilter>();
});
builder.Services.AddOptions<SecurityOptions>().BindConfiguration(SecurityOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<SeedOptions>().BindConfiguration(SeedOptions.SectionName);
builder.Services.AddOptions<BootstrapOptions>().BindConfiguration(BootstrapOptions.SectionName);
builder.Services.AddOptions<DatabaseOptions>().BindConfiguration(DatabaseOptions.SectionName);
builder.Services.AddOptions<GamificationOptions>().BindConfiguration(GamificationOptions.SectionName).ValidateDataAnnotations()
    .Validate(o => LearningClock.IsValidTimeZone(o.TimeZoneId), "Gamification:TimeZoneId белгісіз уақыт белдеуі.").ValidateOnStart();
// Phase 03: AI. Кілт тек secret store-дан. Endpoint әрқашан тексеріледі (HTTPS + рұқсат етілген host); Production-да Enabled=true кілтсіз болса — іске қосылмайды.
var isTesting = builder.Environment.IsEnvironment("Testing");
var isProduction = builder.Environment.IsProduction();
builder.Services.AddOptions<AiOptions>().BindConfiguration(AiOptions.SectionName).ValidateDataAnnotations()
    .Validate(o => o.IsEndpointAllowed(isTesting), "Ai:BaseUrl HTTPS және Ai:AllowedHosts тізіміндегі host болуы керек.")
    .Validate(o => !(isProduction && o.Enabled && !o.HasApiKey), "Ai:Enabled=true, бірақ Ai:ApiKey берілмеген (user-secrets / Ai__ApiKey / secret manager).")
    .Validate(o => o.Provider == "Groq", "Ai:Provider: қазір тек 'Groq' қолдау табады.")
    .ValidateOnStart();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("DefaultConnection конфигурациясы жоқ.");
var sqlite = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString);
if (!Path.IsPathRooted(sqlite.DataSource) && sqlite.DataSource != ":memory:")
{
    // Тұрақты жол: content root-қа қатысты (жұмыс каталогына тәуелді емес), wwwroot-тан тыс.
    sqlite.DataSource = Path.Combine(builder.Environment.ContentRootPath, sqlite.DataSource);
    Directory.CreateDirectory(Path.GetDirectoryName(sqlite.DataSource)!);
}
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(sqlite.ToString()));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.AllowedForNewUsers = true;
})
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<KazakhIdentityErrorDescriber>();

// Қауіпсіздік параметрлері IOptions арқылы runtime-да оқылады (тест/орта конфигурациясы дұрыс қолданылады).
builder.Services.AddOptions<IdentityOptions>().Configure<IOptions<SecurityOptions>>((options, security) =>
{
    options.Lockout.MaxFailedAccessAttempts = security.Value.MaxFailedAccessAttempts;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(security.Value.LockoutMinutes);
});
builder.Services.AddOptions<SecurityStampValidatorOptions>().Configure<IOptions<SecurityOptions>>((options, security) =>
    options.ValidationInterval = TimeSpan.FromSeconds(security.Value.SecurityStampValidationSeconds));
var relaxedCookies = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
builder.Services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme).Configure<IOptions<SecurityOptions>>((options, security) =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "Qadam.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    // Production: cookie тек HTTPS арқылы жіберіледі.
    options.Cookie.SecurePolicy = relaxedCookies ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(security.Value.SessionMinutes);
    options.SlidingExpiration = true;
});
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "Qadam.Antiforgery";
    options.Cookie.SecurePolicy = relaxedCookies ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // AI endpoint-тері: пайдаланушы бойынша (кэш сұраныстары да) — abuse қорғанысы. Provider квотасы бөлек, DB-да.
    options.AddPolicy("ai", context =>
    {
        var ai = context.RequestServices.GetRequiredService<IOptions<AiOptions>>().Value;
        var key = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "ip:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = ai.EndpointRequestsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        });
    });
    options.AddPolicy("auth", context =>
    {
        var security = context.RequestServices.GetRequiredService<IOptions<SecurityOptions>>().Value;
        return RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = security.AuthRateLimitPermits,
                Window = TimeSpan.FromMinutes(security.AuthRateLimitWindowMinutes),
                QueueLimit = 0
            });
    });
});
builder.Services.AddHealthChecks();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<IEnrollmentService, EnrollmentService>();
builder.Services.AddScoped<IProgressService, ProgressService>();
builder.Services.AddScoped<ITestService, TestService>();
builder.Services.AddScoped<IAssignmentService, AssignmentService>();
// Phase 02: gamification және analytics. Барлық XP/Level/Achievement логикасы серверде.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LearningClock>();
builder.Services.AddScoped<IXpLedger, XpLedger>();
builder.Services.AddScoped<IStreakService, StreakService>();
builder.Services.AddScoped<IAchievementService, AchievementService>();
builder.Services.AddScoped<ILeaderboardService, LeaderboardService>();
builder.Services.AddScoped<IGamificationService, GamificationService>();
builder.Services.AddScoped<IXpReconciliationService, XpReconciliationService>();
builder.Services.AddScoped<ITeacherReportService, TeacherReportService>();
builder.Services.AddScoped<IAdminAnalyticsService, AdminAnalyticsService>();
builder.Services.AddScoped<ITeacherDifficultyService, TeacherDifficultyService>();
// Phase 03: AI. Provider — typed HttpClient (redirect өшірулі: Authorization басқа host-қа кетпейді; header-лер логта жасырылады).
builder.Services.AddHttpClient<IAiProvider, GroqAiProvider>(client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    .RedactLoggedHeaders(_ => true);
builder.Services.AddSingleton<AiAvailability>();
builder.Services.AddSingleton<AiHealthState>();
builder.Services.AddScoped<IAiUsageService, AiUsageService>();
builder.Services.AddScoped<IAiConsentService, AiConsentService>();
builder.Services.AddScoped<ILearningInsightsService, LearningInsightsService>();
builder.Services.AddScoped<AiContextBuilder>();
builder.Services.AddScoped<AiExecutor>();
builder.Services.AddScoped<IAiErrorAnalysisService, AiErrorAnalysisService>();
builder.Services.AddScoped<IAiRecommendationService, AiRecommendationService>();
builder.Services.AddScoped<IAiTutorService, AiTutorService>();
builder.Services.AddScoped<IAiStudyPlanService, AiStudyPlanService>();
builder.Services.AddScoped<IAiAdminService, AiAdminService>();
builder.Services.AddScoped<IdentityBootstrapper>();
builder.Services.AddScoped<DevelopmentSeeder>();
var app = builder.Build();

// Security headers барлық жауапқа (static files, redirect, қате беттері) қолданылуы үшін pipeline басында тұр.
app.UseMiddleware<SecurityHeadersMiddleware>();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
else app.UseDeveloperExceptionPage();
app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(name: "areas", pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapHealthChecks("/health");

if (args.Contains(AiSmokeTest.Argument))
{
    // Қолмен live тексеріс: синтетикалық деректер, DB-ға тиіспейді, веб-сервер іске қосылмайды.
    Console.OutputEncoding = System.Text.Encoding.UTF8; // қазақ әріптері Windows консолінде дұрыс көрінуі үшін
    Environment.ExitCode = await AiSmokeTest.RunAsync(app.Services, Console.Out);
    return;
}

await StartupTasks.RunAsync(app);
app.Run();

public partial class Program;
