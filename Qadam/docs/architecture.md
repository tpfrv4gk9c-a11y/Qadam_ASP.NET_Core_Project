# Архитектура

Qadam — бір ASP.NET Core MVC қосымшасы (модульдік монолит). Микросервистер, SPA фреймворктері қолданылмайды.

## Модульдер
| Модуль | Орналасуы | Жауапкершілігі |
|---|---|---|
| Public | `Controllers/` (Home, Courses, Account, Profile) | Басты бет, каталог, курс беті, тіркелу/кіру, профиль |
| Student | `Areas/Student` | Dashboard, сабақ көру, прогресс, тест тапсыру, тапсырмалар |
| Teacher | `Areas/Teacher` | Курс / тақырып / материал / тест / тапсырма CRUD, бағалау, студенттер |
| Admin | `Areas/Admin` | Пайдаланушылар, Teacher құру, бұғаттау, курс модерациясы |
| Domain | `Models/` | EF Core entity-лері (Identity, Learning, Assessment, Gamification, AI, Common) |
| Services | `Services/` | Бизнес-ережелер: `EnrollmentService`, `ProgressService`, `TestService`, `AssignmentService`, `AnalyticsService` |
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
        Svc --> Db[(ApplicationDbContext<br/>EF Core + Identity)]
        Tea -. қарапайым CRUD .-> Db
        Adm -. UserManager / Db .-> Db
        Start["StartupTasks<br/>Migrate → IdentityBootstrapper → DevelopmentSeeder"] --> Db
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
| `Gamification` (Phase 02) | `XpEvent`, `Achievement`, `UserAchievement` |
| `AI` (Phase 03) | `Recommendation`, `AiAnalysis` |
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

## Phase 02/03 үшін дайындық
- `AnalyticsEvent` кестесі нақты оқиғалармен толтырылады (enrollment, материал аяқтау, тест, тапсырма, бағалау, admin аудиті) — геймификация мен аналитика осы оқиғаларға сүйенеді.
- `XpEvent`, `Achievement`, `UserAchievement`, `Recommendation`, `AiAnalysis` кестелері схемада бар, бірақ Phase 01-де UI/логика жоқ (жалған XP көрсетілмейді).
- Толығырақ: [phase-02-handoff.md](phase-02-handoff.md).
