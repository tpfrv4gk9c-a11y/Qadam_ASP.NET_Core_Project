# AI архитектурасы (Phase 03)

> Qadam-дағы AI — **көмекші қабат**: баға, XP, деңгей, жетістік, рейтинг тек детерминистік серверлік логикамен есептеледі.
> AI тек мәтін ұсынады; оның шығысы серверде тексеріледі, сілтемелер мен ID-лер тек сервер берген жиыннан алынады.

## Қабаттар
```
Controller (Areas/Student/Controllers/{Ai,Tutor}Controller, Areas/Admin/Controllers/AiController)
  │  userId тек claim-нен; бөтен ресурс → 404; [ValidateAntiForgeryToken]; AI шақыратын POST → [EnableRateLimiting("ai")]
  ▼
Feature сервистері (Services/AI/{ErrorAnalysis,Recommendations,Tutor,StudyPlans})
  │  иелік, кэш, күйлер (Pending/Completed/Failed/Cancelled/Expired), fallback
  ├─► AiGuards.EnsureReadyAsync  — келісім (UserProfile.AiConsentAt) + конфигурация (AiAvailability)
  ├─► AiContextBuilder           — минималды, жеке деректерсіз контекст (snapshot, жарияланған материалдар), SHA-256 хэш
  │     └─ LearningInsightsService — әлсіз тақырыптар + кандидат материалдар (детерминистік, AI емес)
  ├─► IAiUsageService.ReserveAsync — квота резерві BEGIN IMMEDIATE ішінде (DB-да)
  ├─► AiExecutor                  — provider → валидация → (1 рет repair) → usage Complete/Fail
  │     ├─ AiPromptBuilder + AiPrompts (нұсқаланған шаблон + strict JSON Schema)
  │     ├─ IAiProvider = GroqAiProvider (typed HttpClient)
  │     └─ AiResponseValidator (strict System.Text.Json + бизнес-валидация)
  ▼
SQLite: AiAnalyses, Recommendations, AiConversations/AiMessages, AiStudyPlans/AiStudyPlanItems, AiUsageLogs, UserProfiles.AiConsent*
```

## Негізгі шешімдер
| Шешім | Себеп |
|---|---|
| Provider шақыруы **транзакциядан тыс** | SQLite жазу құлпы 60 секундқа ұсталмайды; резерв пен нәтиже жазу — қысқа бөлек транзакциялар |
| Квота DB-да (`AiUsageLogs`), резерв `BEGIN IMMEDIATE` ішінде | Қайта іске қосу квотаны тазаламайды; параллель сұраныстар лимиттен аса алмайды |
| Квотаға: provider-ге жеткен әр сұраныс (сәтсізі де). Кэш және provider-ге жетпеген сұраныс есептелмейді | Шығын шынайы бақыланады; пайдаланушы кэш үшін «төлемейді» |
| Partial UNIQUE `UX_AiAnalyses_ActiveCacheKey (UserId, TestAttemptId, InputHash) WHERE Status IN (Pending, Completed)` | Бір attempt-ке параллель екі талдау басталмайды |
| Кэш кілті = SHA-256(студент, attempt, контекст хэші, prompt нұсқасы, модель, тіл) | Деректер, prompt немесе модель өзгерсе — жаңа талдау; өзгермесе — AI шақырылмайды |
| Strict JSON Schema (`response_format: json_schema, strict: true`) + серверлік strict парсинг | Provider-ге де, оның шығысына да сенбейміз; белгісіз/жетіспейтін өріс → `InvalidSchema` |
| Ойдан шыққан ID → алынып тасталады; жарамды ештеңе қалмаса → `ValidationFailed` (1 repair әрекеті) | Hallucination студентке көрсетілмейді |
| URL-дерді тек сервер құрады (`asp-action="Resource" asp-route-id`) | AI сілтеме бере алмайды |
| AI мәтіні `LessonContentParser` + Razor encode (`_AiText`, `_AiInline`) | HTML/JS/SVG ешқашан орындалмайды; `**қалың**` және `` `код` `` тек сегмент ретінде |
| Process restart → барлық `Pending` → `Expired` (`StartupTasks`) | Ілініп қалған резерв/талдау болмайды |
| AI-да құралдар (tools/function calling) жоқ | SQL, файл, команда орындау мүмкін емес |

## Сұраныс ағыны: тест қателерін талдау
```mermaid
sequenceDiagram
    participant S as Студент
    participant C as AiController
    participant A as AiErrorAnalysisService
    participant DB as SQLite
    participant G as Groq
    S->>C: POST /Student/Ai/Analyze/{attemptId} (CSRF)
    C->>A: AnalyzeAsync(userId — claim-нен)
    A->>DB: attempt (тек иесі, аяқталған) + snapshot + материалдар
    alt барлығы дұрыс
        A-->>C: AllCorrect (AI шақырылмайды)
    end
    A->>DB: BEGIN IMMEDIATE: кэш/Pending тексеру, квота резерві, Pending жазба (partial UNIQUE)
    alt кэште бар
        A->>DB: CacheHit логы (квота жұмсалмайды)
        A-->>C: Cached
    end
    A->>G: chat/completions (system prompt + DATA, strict JSON schema)
    G-->>A: JSON
    A->>A: strict parse + ID валидациясы (+1 repair)
    A->>DB: AiAnalyses → Completed (немесе Failed/Cancelled), AiUsageLogs жаңарту
    C-->>S: 302 → /Student/Ai/Analysis/{attemptId}
```

## Модульдер мен файлдар
| Файл | Жауапкершілік |
|---|---|
| `Options/AiOptions.cs` | Барлық баптау (квоталар, timeout, retry, лимиттер); `IsEndpointAllowed` |
| `Services/AI/Providers/AiContracts.cs` | `IAiProvider`, `AiRequest/AiResponse/AiUsage`, `AiProviderException` (тұрақты қазақша хабарлар) |
| `Services/AI/Providers/GroqAiProvider.cs` | HTTP, Bearer, body, retry + backoff + jitter, Retry-After, timeout бюджеті, bounded read, parse |
| `Services/AI/Usage/AiUsageService.cs` | `AiAvailability`, квота, `AiUsageLogs`, stale expiry |
| `Services/AI/Usage/AiAdminService.cs` | Admin агрегат статистикасы, health check |
| `Services/AI/Context/*` | `LearningInsightsService` (әлсіз тақырып, кандидаттар), `AiContextBuilder` |
| `Services/AI/Prompts/AiPrompts.cs` | `error-analysis-v1`, `recommendation-v1`, `study-plan-v1`, `tutor-v1` |
| `Services/AI/Validation/*` | `AiResponseValidator`, `AiInlineText` |
| `Services/AI/AiExecutor.cs` | Орындау + repair + usage; `AiConsentService`; `AiGuards` |
| `Services/Analytics/TeacherDifficultyService.cs` | Оқытушыға оқу қиындықтары (DB агрегаты, AI емес) |
| `Infrastructure/AiSmokeTest.cs` | `dotnet run -- --ai-smoke` — нақты provider-мен қолмен тексеріс (синтетикалық деректер) |

## Деректер моделі
Толық схема: [database.md](database.md#phase-03-ai-кестелері). Қысқаша:
- `AiAnalyses` — талдау нәтижесі (валидацияланған JSON ≤ 12000), күй, қате санаты, токендер, prompt нұсқасы, кэш кілті.
- `Recommendations` — бір ұсыныс = бір материал (`ResourceId`), себеп, оқу мақсаты, басымдық, мақсат (new/review), күй, TTL.
- `AiConversations` / `AiMessages` — Tutor тарихы (физикалық жойылады, cascade).
- `AiStudyPlans` / `AiStudyPlanItems` — 7 күндік жоспар; прогресс сақталмайды, `ResourceProgress`-тен есептеледі.
- `AiUsageLogs` — мазмұнсыз журнал: функция, модель, күй, қате санаты, токендер, ұзақтық, provider request id.

## Кеңейту
Жаңа provider: `IAiProvider`-ді іске асырып, `Program.cs`-те тіркеу және `AiOptions.Provider` валидациясын кеңейту. Feature сервистері provider-ге тәуелсіз.
