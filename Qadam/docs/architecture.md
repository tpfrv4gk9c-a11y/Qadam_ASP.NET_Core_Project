# Архитектура

Qadam — бір ASP.NET Core MVC қосымшасы (модульдік монолит). Микросервистер, SPA фреймворктері қолданылмайды.

## Модульдер
| Модуль | Орналасуы | Жауапкершілігі |
|---|---|---|
| Public | `Controllers/` (Home, Courses, Account, Profile) | Басты бет, каталог, курс беті, тіркелу/кіру, профиль |
| Student | `Areas/Student` | Dashboard, сабақ көру, прогресс, тест тапсыру, тапсырмалар, жетістіктер, XP тарихы, рейтинг (`GamificationController`) |
| Teacher | `Areas/Teacher` | Курс / тақырып / материал / тест / тапсырма CRUD, бағалау, студенттер, есептер + CSV (`ReportsController`) |
| Admin | `Areas/Admin` | Пайдаланушылар, Teacher құру, бұғаттау, курс модерациясы, платформа аналитикасы, XP ledger тұтастығы (`GamificationController`) |
| Domain | `Models/` | EF Core entity-лері (Identity, Learning, Assessment, Gamification, AI, Common) |
| Services | `Services/` | Бизнес-ережелер: `EnrollmentService`, `ProgressService`, `TestService`, `AssignmentService`, `AnalyticsService` |
| Gamification | `Services/Gamification/` | `XpLedger`, `LearningClock`, `StreakService`, `AchievementCatalog`/`AchievementService`, `LeaderboardService`, `GamificationService`, `XpReconciliationService` — [gamification.md](gamification.md) |
| Analytics | `Services/Analytics/` | `TeacherReportService`, `AdminAnalyticsService`, `ReportMetrics`, `CsvExport` — [analytics.md](analytics.md) |
| Data | `Data/` | `ApplicationDbContext`, Identity bootstrap, Development seed |
| Infrastructure | `Infrastructure/` | Security headers, бизнес-қате фильтрі, қазақша Identity қателері, startup tasks |

## Архитектура диаграммасы
```mermaid
flowchart LR
    Browser["Браузер<br/>Razor HTML + site.js"] -->|HTTP, cookie, antiforgery| MW
    subgraph App["Qadam (ASP.NET Core MVC, бір процесс)"]
        MW["Middleware<br/>SecurityHeaders → ExceptionHandler → StatusCodePages<br/>→ RateLimiter → AuthN → AuthZ"] --> MVC
        subgraph MVC["MVC"]
            Pub["Controllers/<br/>Home, Courses, Account, Profile"]
            Stu["Areas/Student"]
            Tea["Areas/Teacher<br/>(TeacherControllerBase: ownership)"]
            Adm["Areas/Admin"]
        end
        MVC --> Svc
        subgraph Svc["Services (Scoped)"]
            Enr[EnrollmentService]; Prog[ProgressService]; Tst[TestService]; Asg[AssignmentService]; An[AnalyticsService]
        end
        Enr & Prog & Tst & Asg --> An
        Prog & Tst & Asg -->|сол транзакцияда| XP["XpLedger<br/>(Gamification)"]
        Stu --> Gam["Gamification / Achievement /<br/>Leaderboard сервистері"]
        Tea --> Rep["TeacherReportService"]
        Adm --> Rec["AdminAnalytics /<br/>XpReconciliation"]
        XP & Gam & Rep & Rec --> Db
        Svc --> Db[(ApplicationDbContext<br/>EF Core + Identity)]
        Tea -. қарапайым CRUD .-> Db
        Adm -. UserManager / Db .-> Db
        Start["StartupTasks<br/>Migrate → IdentityBootstrapper → DevelopmentSeeder<br/>→ AchievementCatalog.Sync → (Dev) Reconcile"] --> Db
    end
    Db --> SQLite[("SQLite<br/>Data/qadam.db")]
```

## Қабаттар және тәуелділік бағыты
```
Controllers / Areas  →  Services (Interfaces)  →  ApplicationDbContext (EF Core)  →  SQLite
        ↓                       ↓
   ViewModels             Services/Common (BusinessRule, AttemptSnapshot, AnalyticsEventKeys, UrlSafety)
```
- Бірнеше кестені өзгертетін немесе тұтастық талап ететін әрекеттер (enrollment, прогресс, тест, тапсырма) **тек сервис арқылы** орындалады.
- Қарапайым Teacher CRUD (тақырып атауы, материал мәтіні) контроллерде `TeacherControllerBase` көмегімен жасалады: ол ownership-ті (`Course.TeacherId == UserId`) әр сұраныста тексереді.
- View-лер тек ViewModel/entity көрсетеді; бизнес-есептеу (балл, прогресс, XP) клиентте жасалмайды.

## Entities (`Models/`)
| Бума | Entity-лер |
|---|---|
| `Identity` | `ApplicationUser` (IdentityUser + `FullName`, `IsActive`, `CreatedAt`), `UserProfile` (1:1) |
| `Learning` | `CourseCategory`, `Course`, `Topic`, `Resource`, `Enrollment`, `ResourceProgress` |
| `Assessment` | `Test`, `Question`, `AnswerOption`, `TestAttempt` (+ snapshot), `AttemptAnswer`, `Assignment`, `Submission` |
| `Analytics` | `AnalyticsEvent` |
| `Gamification` (Phase 02) | `XpEvent` (immutable ledger), `Achievement` (каталог), `UserAchievement`; `Learning/CourseCompletion` |
| `AI` (Phase 03) | `Recommendation`, `AiAnalysis`, `AiConversation`, `AiMessage`, `AiStudyPlan`, `AiStudyPlanItem`, `AiUsageLog`, `AiEnums` |
| `Common` | `BaseEntity` (`Id`, `CreatedAt`, `UpdatedAt`), enum-дар (`[Display]` қазақша атаулары), `EnumExtensions.ToDisplay()` |

## ViewModels (`ViewModels/`)
`Account` (Login/Register/Profile/ChangePassword), `Courses` (каталог, курс беті), `Learning` (курс/сабақ көру, Topic/Resource input), `Tests` (Take/Result/History, `QuestionInputModel`), `Assignments` (Details, Assignment/Grade input), `Student`/`Teacher`/`Admin` (dashboard-тар, кесте жолдары). Валидация хабарлары қазақша `DataAnnotations` арқылы.

## Authorization
- Area контроллерлері: `[Authorize(Roles = Roles.Student | Roles.Teacher | Roles.Admin)]` (`Data/Identity/Roles.cs`).
- Ресурс деңгейі: Teacher — `TeacherControllerBase.OwnsCourseAsync/OwnedCourseAsync` (бөтен курс → 404); Student — сервистерде `StudentId == userId` және enrollment + publication status тексерісі; тест әрекеті — `PublicId` + иесі.
- Толығырақ: [security.md](security.md).

## Dependency Injection (`Program.cs`)
| Тіркеу | Lifetime |
|---|---|
| `ApplicationDbContext` (SQLite) | Scoped |
| Identity (`UserManager`, `SignInManager`, `RoleManager`), `KazakhIdentityErrorDescriber` | Scoped |
| `IAnalyticsService`, `IEnrollmentService`, `IProgressService`, `ITestService`, `IAssignmentService` | Scoped |
| `TimeProvider.System`, `LearningClock` | Singleton |
| `IXpLedger`, `IStreakService`, `IAchievementService`, `ILeaderboardService`, `IGamificationService`, `IXpReconciliationService`, `ITeacherReportService`, `IAdminAnalyticsService` | Scoped |
| `GamificationOptions` (`ValidateDataAnnotations` + уақыт белдеуі тексерісі + `ValidateOnStart`) | `IOptions<T>` |
| Phase 03: `AddHttpClient<IAiProvider, GroqAiProvider>` (redirect өшірулі, header-лер логта редакцияланады, `Timeout=Infinite` + CTS бюджеті) | Typed client (transient) |
| Phase 03: `AiAvailability`, `AiHealthState` | Singleton |
| Phase 03: `IAiUsageService`, `IAiConsentService`, `LearningInsightsService`, `AiContextBuilder`, `AiExecutor`, `IAiErrorAnalysisService`, `IAiRecommendationService`, `IAiTutorService`, `IAiStudyPlanService`, `IAiAdminService`, `ITeacherDifficultyService` | Scoped |
| Phase 03: `AiOptions` (`ValidateDataAnnotations` + endpoint/кілт/provider тексерісі + `ValidateOnStart`); rate limiter саясаты `ai` | `IOptions<T>` |
| `IdentityBootstrapper`, `DevelopmentSeeder` | Scoped (startup кезінде scope ішінде) |
| `BusinessExceptionFilter` | MVC global filter |
| Options: `SecurityOptions` (`ValidateDataAnnotations` + `ValidateOnStart`), `SeedOptions`, `BootstrapOptions`, `DatabaseOptions` | `IOptions<T>` |
| Identity lockout, security stamp, auth cookie баптаулары | `AddOptions<T>().Configure<IOptions<SecurityOptions>>(...)` — `Build()`-тен кейін конфигурациядан оқылады (тесттер мәнді ауыстыра алады); rate limiter лимитін әр сұраныста оқиды |

## Сұраныс ағыны (pipeline)
1. `SecurityHeadersMiddleware` — CSP, X-Frame-Options, nosniff және т.б. (қате беттерге де қолданылады).
2. Exception handler + HSTS (Development-тен басқа ортада), `UseStatusCodePagesWithReExecute("/Home/Status/{0}")`.
3. Static files → Routing → Rate limiter (`auth` саясаты: login/register) → Authentication → Authorization.
4. MVC фильтрлері: `AutoValidateAntiforgeryToken` (барлық POST), `BusinessExceptionFilter`.
5. Маршруттар: `{area:exists}/{controller=Dashboard}/{action=Index}/{id?}` және `{controller=Home}/{action=Index}/{id?}`.

## Негізгі шешімдер
- **Тест snapshot.** `TestService.StartAsync` сұрақтар/нұсқалар/дұрыс жауаптарды, тест атауын, өту балын және уақыт шегін `TestAttempt` ішіне JSON ретінде сақтайды. Бағалау тек snapshot бойынша жүреді, сондықтан оқытушы тестті кейін өзгертсе де басталған және аяқталған әрекеттер өзгермейді.
- **Параллель submit.** `SubmitAsync` транзакция ішінде `ExecuteUpdate ... WHERE IsCompleted = 0` арқылы әрекетті "иеленеді"; бір ғана сұраныс жеңеді, қалғандары дайын нәтижені қайтарады. Тест: `ConcurrentSubmissions_ProduceSingleResultAndSingleEvent` (файлдық SQLite, 6 параллель сұраныс).
- **Аналитика атомарлығы.** `IAnalyticsService.StageAsync` оқиғаны негізгі өзгеріспен *бір* `SaveChanges`/транзакцияға қосады. `EventKey` детерминистік (`AnalyticsEventKeys`) және unique index-пен қорғалған, сондықтан қайталанған әрекет екінші оқиға тудырмайды.
- **Бизнес-қателер.** Сервистер `BusinessRule.Violation(...)` лақтырады — бұл `InvalidOperationException`, `Data` ішінде арнайы белгісі бар (бастапқы тесттер дәл осы типті күтеді). Контроллерлер оларды `catch (InvalidOperationException ex) when (ex.IsBusinessRule())` арқылы қазақша хабарға айналдырады; ұсталмай қалғандарын `BusinessExceptionFilter` 400 + түсінікті бетке немесе redirect-ке айналдырады. Жүйелік `InvalidOperationException` (мысалы, EF) бұл белгісіз болғандықтан жасырылмайды.
- **Publication status.** Student тек `Published` курс + `Published` тақырып + `Published` материал/тест/тапсырманы көреді. Прогресс тек міндетті, жарияланған материалдар бойынша есептеледі.
- **Identity bootstrap пен demo seed бөлінген.** `IdentityBootstrapper` (рөлдер + конфигурациядан Admin) барлық ортада жұмыс істейді; `DevelopmentSeeder` тек Development-те және `Seed:Enabled=true` болғанда.
- **Сабақ мазмұны.** `LessonContentParser` қарапайым белгілеуді (`## `, `- `, ```` ``` ````) блоктарға бөледі, ал Razor оларды HTML-encode етіп шығарады — raw HTML ешқашан рендерленбейді.

## Phase 02 шешімдері
- **XP оқу әрекетімен бір транзакцияда.** `ProgressService`/`TestService`/`AssignmentService` `IXpLedger.StageAwardAsync` арқылы XP-ті сол `SaveChanges`/`BEGIN IMMEDIATE` транзакциясына қосады. Ledger `SaveChanges` жасамайды. Ескі тесттер өзгермеуі үшін ledger конструкторда міндетті емес параметр (әдепкісі `XpLedger.CreateDefault`).
- **Жетістіктер commit-тен кейін.** `GamificationHooks.EvaluateQuietlyAsync` — жетістік қатесі оқу әрекетін ешқашан бұзбайды (тек лог), «Жетістіктер» беті ашылғанда қайта тексеріледі.
- **Уақыт.** Барлық «бүгін/апта» есептері `LearningClock` (`TimeProvider` + `Gamification:TimeZoneId`) арқылы — тесттерде `ManualTime`.
- **Есептер оқшаулауы.** `TeacherReportService` әр сұранысты `ReportScope` (оқытушының курстары) арқылы бастайды; бөтен курс/тест → `ReportScopeException` → 404.
- **SQLite busy.** `BusinessExceptionFilter` SQLite 5/6 қатесін 503 + `Retry-After` беті ретінде қайтарады (500 емес).
- **Графиктер.** Chart.js жергілікті; деректер `data-chart` JSON атрибутында, inline script жоқ (CSP `script-src 'self'`).

## Phase 03: AI қабаты
- `Services/AI/*`: provider (Groq, typed HttpClient), квота/журнал (DB), контекст құрастыру, нұсқаланған prompt + strict JSON Schema, шығыс валидациясы, 4 функция (қателерді талдау, материал ұсыну, Tutor, 7 күндік жоспар).
- Негізгі қағидалар: AI бағаны/XP-ті өзгертпейді; provider шақыруы транзакциядан тыс; ID/URL тек серверден; AI мәтіні encode етіледі; dashboard ашылғанда AI шақырылмайды.
- Толығырақ: [ai-architecture.md](ai-architecture.md), [ai-features.md](ai-features.md), [ai-security-privacy.md](ai-security-privacy.md). Келесі кезең: [phase-04-handoff.md](phase-04-handoff.md).
