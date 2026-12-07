# Phase 03 (AI) — техникалық handoff

> Келесі агентке/әзірлеушіге арналған. Phase 02 соңындағы нақты код күйін сипаттайды (2026-12-07). Phase 03 коды **әлі жазылмаған**.

## 0. Міндетті AI функциялары
1. **Материал ұсыну:** студенттің прогресі, нәтижелері және әлсіз тақырыптары негізінде нақты (бар, жарияланған) материалдарды ұсыну.
2. **Қателерді талдау:** нақты `TestAttempt` бойынша қате жауаптарды талдап, түсіндіру.

Екеуі де нақты DB деректерінен құрылуы керек; AI provider қолжетімсіз болса, жалған жауап көрсетпей, адал «қазір қолжетімсіз» күйін көрсету керек.

## 1. Дайын entity-лер (схемада бар, логикасы жоқ)
| Entity | Өрістер | Байланыстар |
|---|---|---|
| `Models/AI/Recommendation` | `UserId`, `CourseId?`, `Type` (≤ 80), `Content` (≤ 4000), `IsDismissed`, `CreatedAt/UpdatedAt` | User (Restrict), Course (SetNull) |
| `Models/AI/AiAnalysis` | `UserId`, `TestAttemptId?`, `Type` (≤ 80), `InputSummary` (≤ 4000), `Result` (≤ 12000), `CreatedAt/UpdatedAt` | User (Restrict), TestAttempt (SetNull) |

`ApplicationDbContext`: `DbSet<Recommendation> Recommendations`, `DbSet<AiAnalysis> AiAnalyses`. Индекс жоқ — Phase 03-те кемінде `(UserId, CreatedAt)` және `AiAnalyses (TestAttemptId, Type)` UNIQUE (бір attempt-ке бір талдау, idempotency) қосу ұсынылады. `Recommendation`-ға нақты материалға сілтеме (`ResourceId?`) және себеп/дереккөз өрісі қажет болуы мүмкін — **жаңа migration** арқылы (алдымен dev DB backup).

## 2. Деректер көздері
### Курс құрылымы
`Course` → `Topic` (`Order`, `Status`) → `Resource` (`Type`, `Order`, `IsRequired`, `Status`, `Content`, `ExternalUrl`). Студентке тек `Published` курс + тақырып + материал. Ұсынылатын материал **міндетті түрде** осы шартпен сүзілуі және студент тіркелген курстан болуы керек.

### Прогресс
- `ResourceProgress (StudentId, ResourceId, CompletedAt)` — UNIQUE.
- `IProgressService.GetCourseProgressAsync(courseId, studentId)` / `GetCoursesProgressAsync(...)` — тек міндетті жарияланған материалдар бойынша %.
- `CourseCompletions` — тарихи аяқтау фактісі.

### Тест нәтижелері (snapshot)
- `TestAttempt`: `PublicId` (URL-дегі идентификатор), `StudentId`, `TestId`, `StartedAt`, `SubmittedAt`, `IsCompleted`, `EarnedPoints`, `MaximumPoints`, `Percentage`, `Passed`, `TestTitleSnapshot`, `PassingPercentageSnapshot`, `QuestionsSnapshotJson` (`AttemptSnapshotSerializer` → `AttemptQuestionSnapshot(QuestionId, Order, Text, Explanation, Type, Points, Options[OptionId, Order, Text, IsCorrect])`).
- `AttemptAnswer`: `QuestionSnapshot`, `SelectedAnswerSnapshot`, `CorrectAnswerSnapshot`, `ExplanationSnapshot`, `IsCorrect`, `PointsAwarded`.
- **Қате жауаптарды алу:**
  ```csharp
  db.AttemptAnswers.AsNoTracking()
    .Where(a => a.TestAttempt.PublicId == attemptId && a.TestAttempt.StudentId == userId
                && a.TestAttempt.IsCompleted && !a.IsCorrect)
    .Select(a => new { a.QuestionSnapshot, a.SelectedAnswerSnapshot, a.CorrectAnswerSnapshot, a.ExplanationSnapshot })
  ```
  Тест кейін өзгерсе де snapshot өзгермейді — AI талдауы attempt уақытындағы мазмұнға сай болады.
- **Question explanation:** `Question.Explanation` (≤ 3000) оқытушы формасында бар, seed сұрақтарында толтырылған; attempt-те `ExplanationSnapshot` ретінде көшіріледі. AI түсіндірмесі оқытушы түсіндірмесін **толықтыруы**, бірақ дұрыс жауапты өзгертпеуі тиіс (дұрыс жауап — тек snapshot-тан).

### Әлсіз тақырыптарды анықтау (ұсыныс үшін кіріс)
Тест `Test.TopicId?` арқылы тақырыпқа байланысады. Тақырып бойынша: аяқталған attempt-тердің орташа `EarnedPoints/MaximumPoints`, `IsCorrect = false` жауаптар саны, аяқталмаған міндетті материалдар. Есептеу формулалары: `Services/Analytics/ReportMetrics` (қайта пайдаланыңыз, жаңа формула ойлап таппаңыз).

### Геймификация және аналитика
- `IGamificationService`: `GetTotalXpAsync`, `GetLevelAsync`, `GetSummaryAsync` (XP, деңгей, streak, соңғы жетістіктер), `GetHistoryAsync`.
- `IAnalyticsService.StageAsync(eventKey, userId, eventType, sourceType, sourceId, metadata)` — оқиғаны негізгі өзгеріспен бір транзакцияда; AI сұраныстарын аудиттеу үшін жаңа `AnalyticsEventTypes` қосуға болады.
- **AI әрекеті XP бермейді** — XP ережелері ([xp-rules.md](xp-rules.md)) өзгертілмесін.

## 3. UI integration points
| Орын | Файл | Не қосуға болады |
|---|---|---|
| Student dashboard | `Areas/Student/Controllers/DashboardController.cs`, `Areas/Student/Views/Dashboard/Index.cshtml`, `StudentDashboardViewModel` | «Сізге ұсынылады» блогы (`NextAction` жанында) |
| Тест нәтижесі | `Areas/Student/Controllers/TestsController.Result`, `Views/Tests/Result.cshtml` | «Қателерді талдау» батырмасы (POST + antiforgery) және сақталған `AiAnalysis` көрсету |
| Teacher dashboard / есептер | `Areas/Teacher/Views/Dashboard/Index.cshtml`, `Reports/Tests` | (міндетті емес) сұрақ қателері бойынша жиынтық түсіндірме |
| Placeholder | `Views/Home/Assistant.cshtml` | Нақты функцияға сілтемемен ауыстыру |

## 4. Ұсынылатын сервис құрылымы
```
Services/AI/
  IAiProvider              // бір әдіс: CompleteAsync(prompt, options, ct) — provider-тәуелсіз
  AnthropicAiProvider      // HttpClient (typed), timeout, retry жоқ немесе шектеулі
  DisabledAiProvider       // кілт жоқ болса — «қолжетімсіз» (жалған мәтін емес)
  AiContextBuilder         // DB → минималды, анонимделген кіріс (тек осы жерде)
  IRecommendationService   // кандидат материалдарды DB-дан таңдайды, AI тек реттейді/түсіндіреді
  IErrorAnalysisService    // attempt қателері → AiAnalysis (бір attempt-ке бір рет, кэш)
Options/AiOptions.cs       // Enabled, Provider, Model, MaxInputChars, Timeout, DailyLimitPerUser
```
Принциптер:
- **Ұсыну детерминистік негізде:** кандидаттар — тек DB-дағы студентке қолжетімді жарияланған материалдар; AI жаңа материал/URL ойлап таппайды. AI жауабындағы `ResourceId` кандидаттар тізімімен тексеріледі.
- Талдау нәтижесі `AiAnalysis`-те сақталады — қайта ашқанда provider қайта шақырылмайды.
- AI шақыруы DB транзакциясының **ішінде болмауы** керек (SQLite жазу құлпын ұзақ ұстамау үшін): алдымен дерек оқу → AI → қысқа транзакцияда сақтау (UNIQUE арқылы idempotent).
- Барлық AI мәтіні Razor арқылы encode етіліп көрсетіледі (`Html.Raw` жоқ, markdown → HTML болса, `LessonContentParser` сияқты қауіпсіз парсер).

## 5. Provider-ге жіберуге болатын / болмайтын деректер
| Жіберуге болады | Жіберуге **болмайды** |
|---|---|
| Сұрақ мәтіні, нұсқалар, дұрыс/таңдалған жауап snapshot-тары, оқытушы түсіндірмесі | Email, толық аты-жөні, `UserId`, IP, cookie, кез келген Identity деректері |
| Тақырып/материал атаулары және қысқа мазмұны | Құпиясөз хештері, security stamp, токендер |
| Агрегатталған көрсеткіштер (тақырып бойынша %, аяқталған материал саны) | Басқа студенттердің деректері, рейтинг атаулары |
| Студент жазған код **тек** студенттің өз сұранысымен және ескертумен | Тапсырмадағы оқытушы пікірлері (оқытушы келісімінсіз), сыртқы URL-дердің мазмұны |

Prompt injection: студент мәтіні мен сұрақ мәтіні — **деректер**, нұсқаулық емес; жүйелік нұсқаулықты бөлек беріңіз және шығысты (ResourceId, ұзындық) серверде валидациялаңыз.

## 6. Rate limiting және конфигурация талаптары
- API кілті **тек** user-secrets / environment variable (`Ai__ApiKey`); source code, `appsettings*.json`, құжаттама, лог — кілтсіз. Кілт жоқ болса — `DisabledAiProvider`, қосымша құламайды.
- Бар `AddRateLimiter` (`auth` саясаты) үлгісімен жаңа `ai` саясаты: пайдаланушы бойынша (partition key — claim `UserId`), мысалы 10 сұраныс / 10 мин; асса — 429 қазақша хабармен.
- Күндік лимит DB-да (`AiAnalyses`/`Recommendations` саны бойынша) — сервер қайта іске қосылса да сақталады.
- Timeout (мысалы 20 с), кіріс ұзындығы шегі, шығыс ұзындығы шегі, provider қатесі → адал хабар (500 емес), лог-та жеке деректер жоқ.
- Модель атауы конфигурацияда; әдепкі — ең соңғы қолжетімді Claude моделі.

## 7. Қазіргі security және тест архитектурасы
- CSP `script-src 'self'`, `connect-src 'self'` — браузерден provider-ге тікелей сұраныс **болмайды**, барлық шақыру серверден.
- `AutoValidateAntiforgeryToken` (барлық POST), area `[Authorize(Roles=...)]`, ownership: Student — `StudentId == claim`, attempt — `PublicId` + иесі; бөтен attempt → 404.
- Бизнес-қате: `BusinessRule.Violation` → қазақша хабар; SQLite busy → 503.
- Тесттер: xUnit; `TestDatabase` (in-memory SQLite + нақты migration), `FileTestDatabase` (параллельдік), `QadamWebFactory` (HTTP pipeline, `CreateBrowserClient`, `LoginOrFailAsync`, `PostFormAsync`), `GamificationKit` + `ManualTime`. AI тесттері үшін `IAiProvider`-дің fake іске асыруын **тек тест жобасында** тіркеңіз (DI override), нақты provider-ге тест кезінде сұраныс жібермеңіз.
- Phase 03-те тексеру қажет: IDOR (бөтен attempt талдауы), CSRF, rate limit 429, кілтсіз режим, prompt injection, ұзын кіріс, provider timeout, бір attempt-ке қайталанған талдау, ұсынылған материалдың жарияланған/қолжетімді екені.
- Бұрынғы 110 тест өзгертілмей өтуі керек.

## 8. Белгілі шектеулер (Phase 02-ден)
- Апталық мақсаттар іске асырылмаған (міндетті емес).
- XP кері алынбайды (әдейі); уақыты белгісіз тарихи курс аяқтаулары backfill-де өткізіледі.
- Курстың соңғы аяқталмаған міндетті материалы архивтелсе, курс автоматты «аяқталды» болмайды (келесі оқу әрекетіне немесе reconciliation-ға дейін).
- `Phase02GamificationAnalytics` migration-ы `XpEvents`-ті қайта құрады (транзакциядан тыс) — Production-да backup міндетті.
- Браузер тесттері тек Chrome/Chromium-да; Safari/Firefox, screen reader — UNVERIFIED.
- SQLite — бір серверлік орнату; AI шақыруларын фондық кезекке шығару қажет болса, бұл шектеуді ескеріңіз.
