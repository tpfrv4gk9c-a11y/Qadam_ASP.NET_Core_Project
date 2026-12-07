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

Тексеру: `dotnet ef migrations has-pending-model-changes` → *No changes have been made to the model since the last migration.*
Бар dev базаға `Phase01Hardening` 2026-12-07 күні деректер жоғалмай қолданылды (алдын ала WAL/SHM-мен бірге backup жасалды).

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
Phase 02/03 кестелері (`XpEvents`, `Achievements`, `UserAchievements`, `Recommendations`, `AiAnalyses`) схемада бар, бірақ Phase 01 логикасы оларға жазбайды (тек `Achievements` анықтамалығы seed-те толтырылады).

## Барлық кестелер (27 + 2 қызметтік)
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
| `XpEvents` *(Phase 02)* | UserId → AspNetUsers (Restrict) | EventKey UNIQUE |
| `Achievements` *(Phase 02)* | — | Code UNIQUE; анықтамалық seed-те |
| `UserAchievements` *(Phase 02)* | UserId → AspNetUsers, AchievementId → Achievements (Restrict) | (UserId, AchievementId) UNIQUE |
| `Recommendations` *(Phase 03)* | UserId → AspNetUsers (Restrict), CourseId → Courses (SetNull) | |
| `AiAnalyses` *(Phase 03)* | UserId → AspNetUsers (Restrict), TestAttemptId → TestAttempts (SetNull) | |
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
| `UserAchievements` | `(UserId, AchievementId)` UNIQUE | Жетістік бір рет беріледі |

Жою саясаты: оқу деректері негізінен `Restrict` — курс/тест/сұрақ физикалық жойылмайды, оның орнына **архивтеледі**. `AttemptAnswers.SelectedAnswerOptionId` `SetNull`: нұсқа қайта құрылса да тарих мәтіндік snapshot-та сақталады.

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
