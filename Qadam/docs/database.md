# Деректер базасы

- СУБД: **SQLite** (`Data Source=Data/qadam.db`, жол ContentRoot-қа қатысты есептеледі). Файл `.gitignore` арқылы repository-ге түспейді.
- ORM: EF Core 10, схема тек migration арқылы өзгереді (`EnsureCreated` қолданылмайды).
- Барлық `decimal` өрістер `precision(7,2)`. `CreatedAt`/`UpdatedAt` `SaveChangesAsync` ішінде UTC бойынша автоматты қойылады.
- SQLite ерекшеліктері: `decimal` бойынша `AVG/ORDER BY` SQL-де жасалмайды — орташа балл жадта есептеледі; кирилл мәтіні үшін `LIKE/Contains` регистрге сезімтал (ASCII-ден тыс әріптерде) — каталог іздеуінің белгілі шектеуі.

## Migration-дар
| Migration | Мазмұны |
|---|---|
| `20261207164458_InitialCreate` | Codex құрған бастапқы схема (Identity + LMS + Phase 02/03 кестелері) |
| `20261207171322_Phase01Hardening` | `TestAttempts`-ке snapshot бағандары: `TestTitleSnapshot`, `PassingPercentageSnapshot`, `TimeLimitMinutesSnapshot`, `QuestionsSnapshotJson`; бұрынғы жолдар `Tests` кестесінен толтырылады (backfill) |
| `20261207220611_Phase03ArtificialIntelligence` | Жаңа `AiConversations`, `AiMessages`, `AiStudyPlans`, `AiStudyPlanItems`, `AiUsageLogs`; `AiAnalyses`-ке күй/модель/prompt нұсқасы/кэш кілті/токендер; `Recommendations`-ке `ResourceId` (FK SetNull), күй, басымдық, мақсат, TTL, batch; `UserProfiles.AiConsentAt`, `AiConsentVersion`; partial UNIQUE `UX_AiAnalyses_ActiveCacheKey`. Ескі жолдар үшін әдепкі мәндер: `AiAnalyses.Status = Expired`, `Recommendations.Status = Expired` (ескі деректер белсенді AI нәтижесі ретінде көрсетілмейді) |
| `20261207183213_Phase02GamificationAnalytics` | Жаңа `CourseCompletions` кестесі; `XpEvents.CourseId` (FK → Courses, Restrict); `UserProfiles`: `LeaderboardOptIn` (әдепкі false), `LeaderboardAlias`, `AcknowledgedLevel` (әдепкі 1); `UserAchievements.SeenAt`; `Achievements`: `Category`, `IconKey`, `IsActive`, `SortOrder`, `Threshold`; индекстер — төменде |

Тексеру: `dotnet ef migrations has-pending-model-changes` → *No changes have been made to the model since the last migration.*
Бар dev базаға `Phase01Hardening` 2026-12-07 күні деректер жоғалмай қолданылды (алдын ала WAL/SHM-мен бірге backup жасалды).
`Phase02GamificationAnalytics` 2026-12-07 күні бар dev базаға алдын ала backup жасалып қолданылды: пайдаланушылар (3), курстар (6), профильдер (3) саны өзгерген жоқ; кейінгі іске қосуда 2 ескі жетістік жазбасы 17-ге дейін синхрондалды, Development reconciliation `+0` нәтиже берді (dev базада тарихи прогресс/attempt жоқ); беттер 200, логта `fail:` жоқ. Тарихи деректерді backfill ету тесттермен тексерілген (`Reconciliation_*`). Таза (бос) базада да `migrate → seed → sync` тексерілді.

`Phase03ArtificialIntelligence` 2026-12-08 күні бар dev базаға `sqlite3 .backup` арқылы backup жасалғаннан кейін қолданылды: `integrity_check` = ok; пайдаланушылар 3, курстар 6, жетістіктер 17, материалдар 36 — өзгерген жоқ. Backup файлы Git-ке қосылмаған.

**Белгілі ескерту:** SQLite `ALTER TABLE ADD CONSTRAINT`-ты қолдамайды, сондықтан EF `XpEvents`-ке FK қосу үшін кестені қайта құрады (rebuild) және бұл қадам migration транзакциясынан тыс орындалатыны туралы ескертеді. Phase 03 migration-ы да `Recommendations` кестесіне FK қосу үшін осындай rebuild жасайды. Сол себепті **migration алдында базаның (WAL/SHM-мен бірге) backup-ы міндетті**; Production-да қызметті тоқтатып қолданыңыз.

## ER-диаграмма (Phase 01 негізгі кестелері)
```mermaid
erDiagram
    AspNetUsers ||--o| UserProfiles : "1:1"
    AspNetUsers ||--o{ Courses : "Teacher (Restrict)"
    CourseCategories ||--o{ Courses : "Restrict"
    Courses ||--o{ Topics : "Restrict"
    Topics ||--o{ Resources : "Restrict"
    Courses ||--o{ Enrollments : ""
    AspNetUsers ||--o{ Enrollments : "Student"
    Resources ||--o{ ResourceProgress : ""
    AspNetUsers ||--o{ ResourceProgress : "Student"
    Courses ||--o{ Tests : ""
    Topics |o--o{ Tests : "SetNull"
    Tests ||--o{ Questions : ""
    Questions ||--o{ AnswerOptions : ""
    Tests ||--o{ TestAttempts : ""
    AspNetUsers ||--o{ TestAttempts : "Student"
    TestAttempts ||--o{ AttemptAnswers : ""
    Questions ||--o{ AttemptAnswers : "Restrict"
    AnswerOptions |o--o{ AttemptAnswers : "SetNull"
    Courses ||--o{ Assignments : ""
    Topics |o--o{ Assignments : "SetNull"
    Assignments ||--o{ Submissions : ""
    AspNetUsers ||--o{ Submissions : "Student / GradedBy"
    AspNetUsers ||--o{ AnalyticsEvents : ""

    Courses {
        int Id PK
        string Slug UK
        string TeacherId FK
        int CategoryId FK
        int Status
        int Difficulty
        datetime PublishedAt
    }
    Topics {
        int Id PK
        int CourseId FK
        int Order
        int Status
    }
    Resources {
        int Id PK
        int TopicId FK
        int Type
        int Order
        bool IsRequired
        int Status
        string Content
        string ExternalUrl
    }
    Enrollments {
        int Id PK
        string StudentId FK
        int CourseId FK
        datetime EnrolledAt
    }
    ResourceProgress {
        int Id PK
        string StudentId FK
        int ResourceId FK
        datetime CompletedAt
    }
    Tests {
        int Id PK
        int CourseId FK
        int TopicId FK
        int PassingPercentage
        int TimeLimitMinutes
        int Status
    }
    Questions {
        int Id PK
        int TestId FK
        int Type
        int Order
        int Points
    }
    AnswerOptions {
        int Id PK
        int QuestionId FK
        int Order
        bool IsCorrect
    }
    TestAttempts {
        int Id PK
        guid PublicId UK
        int TestId FK
        string StudentId FK
        bool IsCompleted
        decimal Percentage
        bool Passed
        string QuestionsSnapshotJson
        int PassingPercentageSnapshot
        int TimeLimitMinutesSnapshot
    }
    AttemptAnswers {
        int Id PK
        int TestAttemptId FK
        int QuestionId FK
        int SelectedAnswerOptionId FK
        string QuestionSnapshot
        string SelectedAnswerSnapshot
        bool IsCorrect
        int PointsAwarded
    }
    Assignments {
        int Id PK
        int CourseId FK
        int TopicId FK
        int MaxScore
        datetime DueDate
        int Status
    }
    Submissions {
        int Id PK
        int AssignmentId FK
        string StudentId FK
        int Revision
        int Status
        int Score
        string GradedById FK
    }
    AnalyticsEvents {
        int Id PK
        string EventKey UK
        string UserId FK
        string EventType
        string SourceType
        datetime OccurredAt
    }
```
Phase 02 кестелерінің диаграммасы: [gamification.md](gamification.md#er-диаграмма-phase-02-бөлігі). Phase 03 кестелері (`Recommendations`, `AiAnalyses`) схемада бар, логикасы жоқ.

## Барлық кестелер (33 + 2 қызметтік)
Барлық кестеде PK — `Id` (`int` autoincrement; Identity кестелерінде `string` GUID немесе composite key).

| Кесте | FK (→ кесте, delete behavior) | Ескерту |
|---|---|---|
| `AspNetUsers` | — | `ApplicationUser`: `FullName`, `IsActive`, `CreatedAt` |
| `AspNetRoles` | — | Student, Teacher, Admin |
| `AspNetUserRoles` | UserId → AspNetUsers (Cascade), RoleId → AspNetRoles (Cascade) | PK (UserId, RoleId) |
| `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens` | UserId → AspNetUsers (Cascade) | Identity стандарты |
| `AspNetRoleClaims` | RoleId → AspNetRoles (Cascade) | Identity стандарты |
| `UserProfiles` | UserId → AspNetUsers (Cascade) | UserId UNIQUE (1:1) |
| `CourseCategories` | — | Slug UNIQUE |
| `Courses` | TeacherId → AspNetUsers (Restrict), CategoryId → CourseCategories (Restrict) | Slug UNIQUE; index (TeacherId, Status) |
| `Topics` | CourseId → Courses (Restrict) | (CourseId, Order) UNIQUE |
| `Resources` | TopicId → Topics (Restrict) | (TopicId, Order) UNIQUE |
| `Enrollments` | CourseId → Courses, StudentId → AspNetUsers (Restrict) | (StudentId, CourseId) UNIQUE |
| `ResourceProgress` | ResourceId → Resources, StudentId → AspNetUsers (Restrict) | (StudentId, ResourceId) UNIQUE |
| `Tests` | CourseId → Courses (Restrict), TopicId → Topics (SetNull) | |
| `Questions` | TestId → Tests (Restrict) | (TestId, Order) UNIQUE |
| `AnswerOptions` | QuestionId → Questions (Restrict) | (QuestionId, Order) UNIQUE |
| `TestAttempts` | TestId → Tests, StudentId → AspNetUsers (Restrict) | PublicId UNIQUE; index (StudentId, TestId, StartedAt); snapshot бағандары |
| `AttemptAnswers` | TestAttemptId → TestAttempts, QuestionId → Questions (Restrict), SelectedAnswerOptionId → AnswerOptions (SetNull) | (TestAttemptId, QuestionId) UNIQUE |
| `Assignments` | CourseId → Courses (Restrict), TopicId → Topics (SetNull) | |
| `Submissions` | AssignmentId → Assignments, StudentId / GradedById → AspNetUsers (Restrict) | (AssignmentId, StudentId, Revision) UNIQUE; CHECK Score ≥ 0 |
| `AnalyticsEvents` | UserId → AspNetUsers (Restrict) | EventKey UNIQUE; index (UserId, OccurredAt) |
| `XpEvents` *(Phase 02)* | UserId → AspNetUsers (Restrict), CourseId → Courses (Restrict, nullable) | EventKey UNIQUE; (UserId, RuleCode, SourceId) UNIQUE; index (UserId, OccurredAt), (CourseId, OccurredAt), (OccurredAt); immutable |
| `Achievements` *(Phase 02)* | — | Code UNIQUE; анықтамалық `AchievementCatalog.SyncAsync` арқылы (барлық ортада) |
| `UserAchievements` *(Phase 02)* | UserId → AspNetUsers, AchievementId → Achievements (Restrict) | (UserId, AchievementId) UNIQUE; index (UserId, SeenAt) |
| `CourseCompletions` *(Phase 02)* | CourseId → Courses, StudentId → AspNetUsers (Restrict) | (StudentId, CourseId) UNIQUE; index (CourseId, CompletedAt) |
| `Recommendations` *(Phase 03)* | UserId → AspNetUsers (Restrict), CourseId → Courses (SetNull), ResourceId → Resources (SetNull) | index (UserId, Status), (UserId, InputHash), ResourceId; `Content` = себеп; күй Active/Opened/Completed/Dismissed/Expired |
| `AiAnalyses` *(Phase 03)* | UserId → AspNetUsers (Restrict), TestAttemptId → TestAttempts (SetNull) | index (UserId, TestAttemptId); partial UNIQUE `UX_AiAnalyses_ActiveCacheKey (UserId, TestAttemptId, InputHash) WHERE Status IN (Pending, Completed)`; `Result` ≤ 12000 (валидацияланған JSON) |
| `AiConversations` *(Phase 03)* | UserId → AspNetUsers (Restrict) | index (UserId, LastMessageAt) |
| `AiMessages` *(Phase 03)* | ConversationId → AiConversations (**Cascade**) | index (ConversationId, CreatedAt); `Content` ≤ 8000; рөл тек сервер қояды |
| `AiStudyPlans` *(Phase 03)* | UserId → AspNetUsers, CourseId → Courses (Restrict) | index (UserId, CourseId, IsActive) |
| `AiStudyPlanItems` *(Phase 03)* | StudyPlanId → AiStudyPlans (**Cascade**) | (StudyPlanId, Day) UNIQUE; `ResourceIds` csv (көрсету кезінде қайта тексеріледі) |
| `AiUsageLogs` *(Phase 03)* | UserId → AspNetUsers (Restrict) | index (UserId, StartedAt), (Status, StartedAt), StartedAt; prompt/жауап мәтіні сақталмайды |
| `__EFMigrationsHistory`, `__EFMigrationsLock` | — | EF Core қызметтік кестелері |

Дереккөз: нақты dev базасынан `sqlite_master` және `pragma_foreign_key_list` (2026-12-07).

## Тұтастық шектеулері (unique / check)
| Кесте | Шектеу | Мақсаты |
|---|---|---|
| `AspNetUsers` | `NormalizedEmail` UNIQUE | Email қайталанбайды |
| `Courses`, `CourseCategories` | `Slug` UNIQUE | URL тұрақтылығы |
| `Topics`, `Resources`, `Questions`, `AnswerOptions` | `(ParentId, Order)` UNIQUE | Рет нөмірі қайталанбайды (ауыстыру уақытша теріс мән арқылы) |
| `Enrollments` | `(StudentId, CourseId)` UNIQUE | Қайталанған тіркелу жоқ |
| `ResourceProgress` | `(StudentId, ResourceId)` UNIQUE | Материал бір рет аяқталады |
| `TestAttempts` | `PublicId` UNIQUE | URL-де болжанбайтын идентификатор (IDOR-ға қарсы) |
| `AttemptAnswers` | `(TestAttemptId, QuestionId)` UNIQUE | Бір сұраққа бір жауап |
| `Submissions` | `(AssignmentId, StudentId, Revision)` UNIQUE; `CHECK (Score IS NULL OR Score >= 0)` | Нұсқа тарихы, теріс балл жоқ; `Score ≤ MaxScore` сервисте тексеріледі |
| `AnalyticsEvents`, `XpEvents` | `EventKey` UNIQUE | Оқиғалар қайталанбайды (idempotency) |
| `XpEvents` | `(UserId, RuleCode, SourceId)` UNIQUE | XP бір көзге бір рет (кілт форматынан тәуелсіз екінші қорғаныс) |
| `UserAchievements` | `(UserId, AchievementId)` UNIQUE | Жетістік бір рет беріледі |
| `CourseCompletions` | `(StudentId, CourseId)` UNIQUE | Курс бір рет аяқталады (тарихи факт) |
| `AiAnalyses` | partial UNIQUE `(UserId, TestAttemptId, InputHash) WHERE Status IN (0,1)` | Бір attempt-ке параллель екі AI талдау басталмайды |
| `AiStudyPlanItems` | `(StudyPlanId, Day)` UNIQUE | Жоспарда әр күн бір рет |

`XpEvents` жолдарын өзгерту/жою `ApplicationDbContext.SaveChangesAsync` деңгейінде тыйым салынған (immutable ledger). `AnalyticsEvents`-ке жаңа index `(EventType, OccurredAt)` есептер үшін қосылды.

Жою саясаты: оқу деректері негізінен `Restrict` — курс/тест/сұрақ физикалық жойылмайды, оның орнына **архивтеледі**. `AttemptAnswers.SelectedAnswerOptionId` `SetNull`: нұсқа қайта құрылса да тарих мәтіндік snapshot-та сақталады.

## Phase 03 AI кестелері
Толық сипаттама және деректер ағыны: [ai-architecture.md](ai-architecture.md). Жеке деректерді азайту мен сақтау саясаты: [ai-security-privacy.md](ai-security-privacy.md).

## Seed деректері
| Деңгей | Саны |
|---|---|
| Курстар (C++, Python, Java, SQL, HTML/CSS, JavaScript) | 6 |
| Тақырыптар (әр курста 3) | 18 |
| Сабақтар (әр тақырыпта 2, құрылымы: Түсіндірме / Мысал / код / Қорытынды / Практикалық жаттығу) | 36 |
| Тесттер (әр курста 2) | 12 |
| Сұрақтар (әр тестте 5, оның ішінде Дұрыс/Жалған) | 60 |
| Тапсырмалар (әр курста 1) | 6 |

Seed idempotent: курс `Slug` бойынша ізделеді, бар болса қайта құрылмайды. Codex қалдырған шаблонды мәтіндер бір рет мағыналы контентпен ауыстырылады (attempt-тары бар тесттерге тиіспейді). Тексерілген: `DevelopmentSeed_HasExpectedVolume_AndIsIdempotent`, `SeedContent_IsMeaningful_AndValidForPublishing`, сондай-ақ нақты dev базасы (`sqlite3` арқылы: 6/18/36/12/60/6).
