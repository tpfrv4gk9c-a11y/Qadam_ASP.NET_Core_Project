# Phase 02 handoff — Gamification & Analytics

Бұл құжат Phase 02-ні бастайтын әзірлеушіге немесе AI агентке арналған: жобаны қайта зерттемей жалғастыруға жеткілікті техникалық ақпарат.
Phase 01 күйі: 63/63 тест, Release build 0 warning, 2 migration, `has-pending-model-changes` таза.
**Бұл файлда Phase 02 функциялары іске асырылмаған — тек дайындық сипатталады.**

## 1. Негізгі типтер

### `ApplicationUser` (`Models/Identity/ApplicationUser.cs`)
`IdentityUser` + `FullName` (160), `Bio`, `IsActive` (false → кіру мүмкін емес, сессия жойылады), `CreatedAt`, `Profile` (1:1 `UserProfile`: `Biography`, `AvatarPath`). Рөлдер — `Data/Identity/Roles.cs` (`Student`, `Teacher`, `Admin`). XP/level өрістерін бұл класқа **қоспаңыз** — олар `XpEvents`-тен есептеледі.

### `ApplicationDbContext` (`Data/ApplicationDbContext.cs`)
- `IdentityDbContext<ApplicationUser>`; барлық `DbSet`-тер, соның ішінде `XpEvents`, `Achievements`, `UserAchievements`, `AnalyticsEvents`, `Recommendations`, `AiAnalyses`.
- `SaveChangesAsync` override: `BaseEntity.CreatedAt/UpdatedAt` UTC қояды.
- `decimal` → precision(7,2). SQLite-та `decimal` агрегациясы жоқ — жадта есептеңіз немесе `int` өрістерді қолданыңыз.

### `XpEvent` (`Models/Gamification/XpEvent.cs`) — схема дайын, жазушы жоқ
`UserId` FK (Restrict), `EventKey` (200, UNIQUE), `SourceType` (80), `SourceId` (100), `RuleCode` (80), `Points` (int), `OccurredAt`.

### `Achievement` / `UserAchievement`
- `Achievement`: `Code` (80, UNIQUE), `Name`, `Description`. Seed: `FIRST_COURSE` ("Алғашқы қадам"), `FIRST_TEST` ("Білім сынағы") — `DevelopmentSeeder` ішінде, тек кесте бос болса.
- `UserAchievement`: `UserId`, `AchievementId`, `AwardedAt`; `(UserId, AchievementId)` UNIQUE — қайталап беру DB деңгейінде мүмкін емес.

### `AnalyticsEvent` (`Models/Analytics/AnalyticsEvent.cs`)
`EventKey` (200, UNIQUE), `UserId` FK (Restrict), `EventType` (80), `SourceType` (80), `SourceId` (100), `MetadataJson` (4000, nullable), `OccurredAt`. Индекс: `(UserId, OccurredAt)`.

## 2. `AnalyticsService` (`Services/Implementations/AnalyticsService.cs`)
- `Task<bool> StageAsync(eventKey, userId, eventType, sourceType, sourceId, metadata?)` — оқиғаны `DbContext`-ке **қосады, бірақ сақтамайды**. Алдымен `Local`, содан кейін DB-дан `EventKey` бар-жоғын тексереді; бар болса `false`. Шақырушы өз `SaveChanges`/транзакциясы ішінде сақтайды.
- `Task RecordAsync(...)` — бөлек аудит оқиғасы үшін: `StageAsync` + бірден `SaveChanges`; UNIQUE бұзылса (параллель), жазба detach етіліп, қате жұтылады.
- `metadata` → `System.Text.Json` арқылы `MetadataJson`.

## 3. Event types және кілт форматы (`Services/Common/AnalyticsEventTypes.cs`)
| `EventType` | Кім / қашан | `SourceType` / `SourceId` | `EventKey` форматы | `MetadataJson` |
|---|---|---|---|---|
| `CourseEnrolled` | Student курсқа тіркелді | `Course` / courseId | `course-enrolled:{studentId}:{courseId}` | — |
| `ResourceCompleted` | Материал аяқталды | `Resource` / resourceId | `resource-completed:{studentId}:{resourceId}` | `{courseId}` |
| `TestPassed` / `TestCompleted` | Тест тапсырылды (өтті / өтпеді) | `TestAttempt` / attemptId | `test-completed:{attemptId}` | `{testId, percentage, earned, maximum, passed}` |
| `AssignmentSubmitted` | Тапсырма жіберілді (әр revision) | `Assignment` / assignmentId | `assignment-submitted:{assignmentId}:{studentId}:r{revision}` | `{revision}` |
| `AssignmentGraded` | Бірінші рет бағаланды (қайта бағалау жаңа оқиға емес) | `Submission` / submissionId | `assignment-graded:{submissionId}` | `{assignmentId, score, maxScore, revisionRequired}` — бірінші бағалау мәндері; өзекті балды `Submissions.Score`-тан оқыңыз |
| `TeacherCreated`, `UserLocked`, `UserUnlocked`, `CourseStatusChanged` | Admin аудиті (`UserId` = admin) | `User` / `Course` | `audit:{action}:{guid}` | мысалы `{email}`, `{from, to}` |

Кілттер тек `AnalyticsEventKeys` статикалық әдістерімен құрылады — қолмен жол жазбаңыз.

## 4. Қайталанған оқиғадан қорғау
1. `StageAsync` алдын ала тексеру (`Local` + DB).
2. DB `EventKey` UNIQUE индексі — параллель жағдайда екінші `SaveChanges` `DbUpdateException` береді; сервистер оны "бұрын орындалған" деп өңдейді (enrollment/прогресс — `false`, тест — дайын нәтиже).
3. Тест submit — транзакция + `ExecuteUpdate ... WHERE IsCompleted = 0` "claim"; тек жеңген сұраныс оқиға қосады. Тесттер: `ConcurrentSubmissions_ProduceSingleResultAndSingleEvent`, `DuplicateSubmit_RecordsAnalyticsEventOnce`.

## 5. Workflow-лар және транзакция шекаралары
| Workflow | Кіру нүктесі | Тексерістер | Бір транзакцияда сақталатыны |
|---|---|---|---|
| Enrollment | `EnrollmentService.EnrollAsync(courseId, studentId)` ← `CoursesController.Enroll` | Курс `Published`; бар болса `false` | `Enrollment` + `CourseEnrolled` (бір `SaveChanges`) |
| Материал аяқтау | `ProgressService.CompleteResourceAsync(resourceId, studentId)` ← `Student/LearningController.Complete` | Материал + тақырып + курс `Published`, student enrolled; бар болса `false` | `ResourceProgress` + `ResourceCompleted` (бір `SaveChanges`) |
| Тест бастау | `TestService.StartAsync(testId, studentId)` | Тест/курс/тақырып `Published`, enrolled, сұрақтар валид; белсенді әрекет болса соны қайтарады | `TestAttempt` + JSON snapshot (транзакция) |
| Тест тапсыру | `TestService.SubmitAsync(publicId, studentId, answers)` | Иесі, мерзімі (+30 с), snapshot бойынша сұрақ/нұсқа | claim `UPDATE` + `AttemptAnswers` + балл `UPDATE` + `TestPassed/TestCompleted` (бір транзакция) |
| Тапсырма жіберу | `AssignmentService.SubmitAsync(...)` | Жарияланған, enrolled, URL қауіпсіз, revision ережесі, мерзім (бірінші жіберуге) | `Submission` + `AssignmentSubmitted` (бір `SaveChanges`) |
| Бағалау | `AssignmentService.GradeAsync(submissionId, teacherId, score, feedback, revisionRequired)` | Иесі оқытушы, `0 ≤ score ≤ MaxScore`, жаңа revision жоқ | `Submission` жаңарту + `AssignmentGraded` (бірінші рет қана) |

## 6. Gamification қосуға ұсынылатын integration points
- **Ұсынылады — оқиға проекторы:** `BackgroundService` `AnalyticsEvents`-ті `Id` өсу ретімен оқып, ережелер бойынша `XpEvent` және `UserAchievement` жазады. `XpEvent.EventKey = "xp:{analyticsEventKey}:{ruleCode}"` → қайта өңдеу қауіпсіз. Соңғы өңделген `Id` үшін жаңа кесте (мысалы `ProjectionCheckpoints`) — **жаңа migration**.
- **Балама — синхронды:** `IXpService.StageAsync(...)` жоғарыдағы әр сервисте `analytics.StageAsync`-тен кейін, сол `SaveChanges` ішінде (Phase 01 үлгісі). Қарапайым, бірақ 4 сервисті өзгертеді.
- Ереже мысалдары: `ResourceCompleted` +10; `TestPassed` +30 (бір тестке тек бірінші өту — кілтте `testId` қолданыңыз); `AssignmentGraded` `round(score / maxScore * 50)`. `FIRST_COURSE` ← бірінші `CourseEnrolled`; `FIRST_TEST` ← бірінші `TestPassed/TestCompleted`.
- Level — жалпы XP-ден есептелетін таза функция (сақтамаңыз). XP клиенттен ешқашан қабылданбайды.

## 7. Dashboard құрылымы
| Рөл | Контроллер | ViewModel | View |
|---|---|---|---|
| Student | `Areas/Student/Controllers/DashboardController.cs` | `StudentDashboardViewModel` (`ViewModels/Student/StudentViewModels.cs`): курстар + прогресс, соңғы тесттер, тапсырмалар, санауыштар | `Areas/Student/Views/Dashboard/Index.cshtml` |
| Teacher | `Areas/Teacher/Controllers/DashboardController.cs` | `TeacherDashboardViewModel` (`ViewModels/Teacher/TeacherViewModels.cs`) | `Areas/Teacher/Views/Dashboard/Index.cshtml` |
| Admin | `Areas/Admin/Controllers/DashboardController.cs` | `AdminDashboardViewModel` (`ViewModels/Admin`): Users, Students, Teachers, Courses, PublishedCourses, Enrollments, Attempts | `Areas/Admin/Views/Dashboard/Index.cshtml` |

Layout: `Views/Shared/_DashboardLayout.cshtml` (sidebar сілтемелері). Барлық сандар тікелей DB сұраныстарынан.

## 8. Phase 02 кезінде өзгертілетін файлдар (болжам)
- Жаңа: `Services/Interfaces/IGamificationService.cs`, `Services/Implementations/GamificationService.cs` (+ проектор), `Services/Common/XpRules.cs`, `ViewModels/Gamification/*`, `Migrations/*_Phase02*.cs`, `Tests/GamificationTests.cs`.
- Өзгереді: `Program.cs` (DI, hosted service), Student/Teacher/Admin dashboard контроллерлері + ViewModel + View, `Views/Home/Games.cshtml` (placeholder орнына нақты бет), `Data/Seed/DevelopmentSeeder.cs` (жетістіктер тізімі), Teacher/Admin аналитика бөлімдері.
- Синхронды нұсқа таңдалса: `EnrollmentService`, `ProgressService`, `TestService`, `AssignmentService`.

## 9. Университет есептері бойынша дайындық
| Міндетті есеп | Дереккөз | Phase 01 күйі |
|---|---|---|
| Курс прогресі | `ResourceProgress` + `ProgressService` | Бар (Student dashboard, Teacher Students беті) |
| Тест нәтижелері | `TestAttempts`, `AttemptAnswers` (+ snapshot) | Бар (тарих, Teacher орташа балл) |
| Студент белсенділігі | `AnalyticsEvents` | Деректер жиналады, есеп беті — Phase 02 |
| XP және жетістіктер | `XpEvents`, `UserAchievements` | Схема бар — Phase 02 |
| Оқытушының жиынтық есебі | Teacher dashboard + Students | Негізгі сандар бар; кеңейтілген есеп — Phase 02 |

## 10. Тест архитектурасы
- `Tests/Qadam.Tests.csproj` (xUnit 2.9, `Microsoft.AspNetCore.Mvc.Testing`); негізгі жоба `Tests/**`-ті компиляциядан шығарады (`<Compile Remove="Tests\**\*.cs" />`).
- `TestDatabase` (in-memory SQLite + `Migrate`), `FileTestDatabase` (параллельдік үшін), `QadamWebFactory` (уақытша файл DB, `Testing` ортасы), `SeededWebFactory` (Development + seed).
- Көмекшілер: `TestData` (курс/тест құру), `HttpTestExtensions` (`LoginAsync`, `PostFormAsync` — antiforgery токенімен), `BusinessAssert.AssertBusinessRuleAsync`.
- Phase 02 үшін міндетті тесттер: XP idempotency (екі рет өңдеу → бір XP), параллель проектор, жетістік бір рет, XP тек серверде, dashboard сандары.

## 11. Сақталатын ережелер
- Схема тек жаңа migration арқылы; бар migration-дарды өзгертпеңіз.
- Бизнес-қате: `throw BusinessRule.Violation("қазақша хабар")` (`InvalidOperationException` + белгі).
- Бірнеше кестеге жазу — бір `SaveChanges` немесе явный транзакция; idempotency — UNIQUE `EventKey`.
- Жалған сандар/XP көрсетпеңіз; дайын емес функция — адал placeholder.

## 12. Белгілі шектеулер / техникалық қарыз
- EF `MultipleCollectionIncludeWarning` кейбір Teacher/seed сұраныстарында — көлем өссе `AsSplitQuery()`.
- Каталог іздеуі кирилл үшін регистрге сезімтал (SQLite `LIKE`) — `NormalizedTitle` бағаны немесе FTS5.
- `DueDate` UTC ретінде сақталады және көрсетіледі; пайдаланушы уақыт белдеуі жоқ.
- `style-src 'unsafe-inline'` CSP-де қалды.
- In-memory rate limiter және SQLite — бір инстансқа арналған.
