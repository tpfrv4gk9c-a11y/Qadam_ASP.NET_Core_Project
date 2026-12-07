# Геймификация (Phase 02)

XP ережелері бөлек: [xp-rules.md](xp-rules.md). Барлық логика `Services/Gamification/` ішінде, серверде.

## Компоненттер
| Сервис | Жауапкершілігі |
|---|---|
| `XpLedger` | Марапатты оқу әрекетінің транзакциясына қосу (SaveChanges жасамайды); курс аяқталуын тексеру |
| `LearningClock` | `TimeProvider` + `Gamification:TimeZoneId` (әдепкі appsettings: `Asia/Almaty`) — күн/апта шекаралары |
| `StreakService` | Белсенділік күндері, ағымдағы/ең ұзын streak, соңғы 7 күн |
| `AchievementCatalog` | 17 жетістіктің анықтамалығы, барлық ортада idempotent upsert (`StartupTasks`) |
| `AchievementService` | Метрикалар, жетістіктерді бағалау, «көрілмеген» хабарламалар |
| `LeaderboardService` | Барлық уақыт / апта / курс рейтингі |
| `GamificationService` | Dashboard жиынтығы, XP тарихы, деңгей хабарламасы, рейтинг баптауы |
| `XpReconciliationService` | Backfill, dry-run, ledger тұтастығы |

## ER-диаграмма (Phase 02 бөлігі)
```mermaid
erDiagram
    AspNetUsers ||--o{ XpEvents : "алады"
    AspNetUsers ||--o| UserProfiles : "баптаулар"
    AspNetUsers ||--o{ UserAchievements : "ашады"
    Achievements ||--o{ UserAchievements : ""
    AspNetUsers ||--o{ CourseCompletions : "аяқтайды"
    Courses ||--o{ CourseCompletions : ""
    Courses ||--o{ XpEvents : "курс XP"
    XpEvents {
        int Id
        string UserId
        string EventKey "UNIQUE"
        string RuleCode
        string SourceType
        string SourceId
        int Points
        int CourseId "nullable"
        datetime OccurredAt
    }
    CourseCompletions {
        int Id
        int CourseId
        string StudentId
        datetime CompletedAt
        int RequiredResourcesAtCompletion
    }
    Achievements {
        int Id
        string Code "UNIQUE"
        string Name
        string Category
        int Threshold
        string IconKey
        bool IsActive
    }
    UserAchievements {
        string UserId
        int AchievementId
        datetime AwardedAt
        datetime SeenAt "nullable"
    }
    UserProfiles {
        string UserId
        bool LeaderboardOptIn "әдепкі false"
        string LeaderboardAlias
        int AcknowledgedLevel
    }
```

## Sequence: материалды аяқтау
```mermaid
sequenceDiagram
    participant S as Student (браузер)
    participant C as LearningController
    participant P as ProgressService
    participant L as XpLedger
    participant DB as SQLite
    participant A as AchievementService
    S->>C: POST /Student/Learning/Complete (antiforgery)
    C->>P: CompleteResourceAsync(resourceId, claim-тағы userId)
    P->>DB: BEGIN IMMEDIATE
    P->>DB: ResourceProgress бар ма? (қайта тексеру)
    P->>L: StageAwardAsync(RESOURCE_COMPLETED)
    P->>DB: SaveChanges (progress + analytics + XP)
    P->>L: StageCourseCompletionIfReachedAsync
    L->>DB: CourseCompletion + COURSE_COMPLETED (керек болса)
    P->>DB: COMMIT
    Note over P,DB: UNIQUE бұзылса → idempotent false, 500 емес
    P->>A: EvaluateAsync (commit-тен кейін, қате болса тек лог)
    A->>DB: UserAchievement (UNIQUE UserId+AchievementId)
    C-->>S: Redirect → келесі бетте бір реттік хабарлама (toast)
```

## Жетістіктер (17)
| Код | Атауы | Шарт |
|---|---|---|
| FIRST_STEP | Алғашқы қадам | 1 сабақ |
| STUDY_5 / STUDY_20 | Білімге құштар / Зерттеуші | 5 / 20 сабақ |
| FIRST_TEST | Алғашқы жеңіс | 1 тесттен өту |
| PERFECT_SCORE | Мерген | бір тесттен 100% |
| TEST_MASTER | Білімпаз | 10 түрлі тесттен өту |
| FIRST_ASSIGNMENT / CODER | Алғашқы практика / Бағдарламашы | 1 / 5 тапсырма ≥ 60% (қорытынды баға) |
| FIRST_COURSE | Білім жолы | 1 курсты аяқтау |
| XP_100 / XP_500 / XP_1000 | — | жалпы XP |
| LEVEL_5 / LEVEL_10 | Жаңа белес / Тәжірибелі | деңгей |
| STREAK_3 / STREAK_7 / STREAK_30 | Тұрақтылық / Тоқтаусыз / Темір тәртіп | ең ұзын streak |

Ережелер: әр студентке бір рет (UNIQUE), concurrency-safe (әр жетістік бөлек сақталады), **қосымша XP бермейді**. Жетістік — туынды күй: әрекеттен кейін және «Жетістіктер» бетін ашқанда idempotent тексеріледі, сондықтан өткізіп алынған марапат өзін-өзі түзейді. Иконкалар `Views/Shared/_Icon.cshtml` ішіндегі whitelist бойынша (белгісіз `IconKey` → star); DB мәні ешқашан HTML ретінде рендерленбейді.

## Streak
- Белсенділік күндері: `ResourceProgress.CompletedAt`, аяқталған `TestAttempt.SubmittedAt`, `Submission.SubmittedAt` (тек студент әрекеттері).
- UTC сақталады, күн шекарасы — `Gamification:TimeZoneId`.
- Current: бүгін белсенді болса бүгіннен, әйтпесе кеше белсенді болса кешеден артқа қарай; кешегі streak бүгін күн біткенше сақталады. Тарих өзгертілмейді.

## Рейтинг
- Тек `XpEvents`. Қатысушы: `LeaderboardOptIn = true` (әдепкі **өшірулі**), `IsActive`, Student рөлі.
- Атау: бүркеншік ат немесе «Аты Т.»; email ешқашан көрсетілмейді (бүркеншік атта `@` рұқсат етілмейді).
- Тең XP: сол XP-ке ертерек жеткен жоғары, содан кейін `UserId` (тұрақты).
- Апта — дүйсенбі 00:00 (конфигурацияланған уақыт белдеуі). Курс рейтингі: тек сол курсқа тіркелгендер, тек `CourseId` сол курс болатын XP; студент тек өз курстарының рейтингін аша алады.

## Курс аяқталуы
Phase 01 прогресс формуласы сақталды: тек **міндетті, жарияланған** материалдар (жарияланған тақырыпта). Тесттер мен тапсырмалар курс аяқталуына кірмейді (UI мен есептерде түсіндірілген). Міндетті материалы жоқ курс ешқашан аяқталмайды. `CourseCompletion` бір рет жазылады және мазмұн кейін өзгерсе де сақталады.

## Хабарламалар (toast)
`GamificationToastsViewComponent` (`_DashboardLayout`, тек Student): жаңа жетістіктер (`SeenAt` шартты UPDATE) және жаңа деңгей (`AcknowledgedLevel` шартты UPDATE). Бетті жаңарту немесе екінші қойынды хабарламаны қайталамайды.

## XP оқиғасының өмірлік циклі
1. Студент оқу әрекетін жасайды (POST, antiforgery, `userId` тек claim-нен).
2. Сервис `BEGIN IMMEDIATE` транзакциясын ашып, күйді қайта тексереді (бұрын аяқталған ба, attempt иесі ме, баға қорытынды ма).
3. `XpLedger.StageAwardAsync` детерминистік кілтпен `XpEvent` қосады (бар болса — ештеңе жасамайды); материал үшін `StageCourseCompletionIfReachedAsync`.
4. Бір `SaveChanges` + `COMMIT`: оқу әрекеті, аналитика оқиғасы және XP бірге сақталады немесе бірге сақталмайды.
5. Commit-тен кейін жетістіктер бағаланады; келесі бетте хабарлама бір рет көрсетіледі.
6. Жазба ешқашан өзгертілмейді/жойылмайды; `TotalXp`, деңгей, рейтинг, есептер — ledger-ден оқылады.

## Concurrency
- SQLite `BEGIN IMMEDIATE` жазу құлпын транзакция басында алады — екі параллель сұраныс бірдей «әлі жоқ» күйін көре алмайды.
- Соңғы қорғаныс — DB: `EventKey` UNIQUE, `(UserId, RuleCode, SourceId)` UNIQUE, `CourseCompletions (StudentId, CourseId)` UNIQUE, `UserAchievements (UserId, AchievementId)` UNIQUE. UNIQUE бұзылуы idempotent нәтижеге айналады (500 емес).
- Хабарламалар шартты `ExecuteUpdate` арқылы «иеленеді» (`SeenAt IS NULL`, `AcknowledgedLevel < level`) — екі қойынды бір хабарламаны екі рет көрсетпейді.
- Ұзақ құлып (SQLite busy, 5/6) → 503 + `Retry-After`.
- Тесттер: `GamificationConcurrencyTests` (файлдық SQLite, нақты параллель connection-дар).

## Backfill
Толығырақ: [xp-rules.md](xp-rules.md#backfill--reconciliation). Қысқаша: сақталған `ResourceProgress`, өткен attempt-тер, қорытынды бағалар және уақыты сенімді курс аяқтаулары бойынша, бастапқы уақытпен, idempotent; Admin бетінде preview және нәтиже санмен көрсетіледі.

## Конфигурация
`appsettings.json → Gamification`: XP сомалары, `AssignmentPassThresholdPercent`, `XpPerLevel`, `TimeZoneId`, `LeaderboardPageSize`, `ReconcileOnStartup`. Барлығы іске қосылғанда валидацияланады (`ValidateOnStart`; жарамсыз уақыт белдеуі — қосымша басталмайды). Кесте: [setup.md](setup.md#конфигурация-бөлімдері).

## Белгілі шектеулер
- `ReconcileOnStartup` курс аяқтауын уақыты белгісіз болса өткізеді — мұндай жағдай Admin бетінде санмен көрсетіледі.
- Мұғалім курстың соңғы аяқталмаған міндетті материалын архивтесе, студент автоматты «аяқтады» болмайды (жаңа оқу әрекеті болғанша немесе reconciliation-ға дейін).
- Апталық мақсаттар (міндетті емес функция) іске асырылмады.
