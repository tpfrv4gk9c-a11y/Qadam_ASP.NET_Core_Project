# Phase 03 — Artificial Intelligence & Personalized Learning: қорытынды есеп

> Күні: 2026-12-08. Бағалау әдісі Phase 01/02-дегідей (COMPLETE = 1, PARTIAL = 0.5, MISSING = 0).
> **Маңызды:** осы ортада Groq API кілті жоқ. Барлық AI функциялары fake provider (xUnit) және жергілікті mock Groq-compatible сервер (браузер E2E) арқылы тексерілді. **Нақты Groq API-мен тексеріс жүргізілмеді — UNVERIFIED.**

## 1. Phase 02-ден қабылданған бастапқы жағдай
Phase 01 (Core LMS) және Phase 02 (Gamification & Analytics) аяқталған: 110 тест, 0 warning, 5 есеп, XP ledger. AI бөлігінде тек схема (`Recommendation`, `AiAnalysis`) және адал placeholder `/Home/Assistant` болды. Uncommitted өзгерістер сақталды, бұрынғы 110 тест өзгертілмеді.

## 2. Phase 03 ауқымы
| Функция | Талап | Нәтиже |
|---|---|---|
| Тест қателерін AI арқылы талдау | Міндетті, ең жоғары басымдық | Іске асты |
| AI материал ұсынысы + «Жүйелік ұсыным» fallback | Міндетті, ең жоғары басымдық | Іске асты |
| AI Tutor | Міндетті емес | Іске асты |
| 7 күндік оқу жоспары | Міндетті емес | Іске асты |
| Dashboard / Teacher / Admin интеграциясы | Міндетті | Іске асты |
| Толық UI/UX redesign | Кірмейді | Жасалмады — [phase-04-handoff.md](phase-04-handoff.md) |

## 3. AI архитектурасы
Controller → Feature сервистері → `AiGuards` (келісім + конфигурация) → `AiContextBuilder` → `IAiUsageService.ReserveAsync` (квота, `BEGIN IMMEDIATE`) → `AiExecutor` (provider → валидация → 1 repair → usage). AI — көмекші қабат: баға, XP, деңгей, жетістік детерминистік серверлік логикада қалды. Толығырақ: [ai-architecture.md](ai-architecture.md).

## 4. Groq provider интеграциясы
`GroqAiProvider` — typed `HttpClient`, OpenAI-compatible `chat/completions`, модель `openai/gpt-oss-120b`, `Authorization: Bearer` тек серверде. Body: `max_completion_tokens`, `include_reasoning=false`, `reasoning_effort`, strict `json_schema`. Retry (5xx, 429 + `Retry-After`, backoff + jitter), жалпы timeout бюджеті, caller cancellation, 1 MB bounded read, `finish_reason=length` → Truncated. Қателер тұрақты қазақша хабарламаларға санатталады (provider денесі көрсетілмейді).

## 5. Конфигурация және API кілтін сақтау
`appsettings.json` → `Ai` бөлімі (`Enabled=false`, `ApiKey=""`). Development-та `Enabled=true`, бірақ кілт жоқ. Кілт тек user-secrets / env / secret manager арқылы (`Ai:ApiKey`); кодта, конфигурацияда, frontend-те, логта, Admin бетінде, құжаттамада жоқ. `BaseUrl` тек HTTPS + `AllowedHosts`; loopback тек `Testing` ортасында `AllowLocalhostForTesting=true` болғанда. Нұсқаулық: [ai-setup.md](ai-setup.md).

## 6. Квота, лимиттер, параллельдік
DB-ға негізделген квота (`AiUsageLogs`): минутына 5, күніне 30 сұраныс, күндік 120 000 токен бюджеті, студентке 1 параллель, жалпы 4 параллель; endpoint rate limit (`ai` policy). Резерв `BEGIN IMMEDIATE` ішінде, provider шақыруы транзакциядан тыс. Restart-та `Pending` → `Expired`. Тесттер: `AiQuotaTests` (4).

## 7. Usage журналы және кэш
Журнал мазмұнсыз: функция, модель, күй, қате санаты, токендер, ұзақтық, provider request id. Кэш кілті = SHA-256 (студент, attempt, контекст хэші, prompt нұсқасы, модель, тіл); кэштен берілген жауап квотаны жұмсамайды.

## 8. Келісім (consent)
`UserProfile.AiConsentAt` + `AiConsentVersion`. Келісімсіз бірде-бір дерек provider-ге жіберілмейді (`WithoutConsent_NoDataIsSent`, E2E 4–6). Келісімді қайтаруға болады (E2E 26); AI-сыз барлық оқу функциялары жұмыс істейді.

## 9. Контекст құрастыру және деректерді азайту
Жіберілетіні: курс/тақырып/тест атаулары, балл, қате сұрақтар snapshot-тан (мәтін, нұсқалар, студент және дұрыс жауап, оқытушы түсіндірмесі), материалдардың қысқаша мазмұны (≤ 220 таңба), прогресс, әлсіз тақырыптар. Жіберілмейтіні: аты-жөні, email, user ID, құпиясөз, IP, басқа студенттер, тапсырма жауаптары, XP. E2E mock әр сұраныста email үлгісін іздеді — 0. Толығырақ: [ai-security-privacy.md](ai-security-privacy.md).

## 10. Prompt-тар және JSON Schema
Нұсқаланған шаблондар: `error-analysis-v1`, `recommendation-v1`, `study-plan-v1`, `tutor-v1`. System prompt бөлек; деректер «UNTRUSTED DATA» JSON блогында. Strict JSON Schema-лардың strict режимге үйлесімділігі тестпен тексерілді. AI-да құралдар (tools/function calling) жоқ — SQL, файл, команда мүмкін емес.

## 11. Шығыс валидациясы және hallucination қорғанысы
Strict `System.Text.Json` парсинг (белгісіз/жетіспейтін өріс → `InvalidSchema`), ұзындық шектері, бизнес-валидация. ID тек сервер берген жиыннан; ойдан шыққан ID алынып тасталады (E2E-де 999999 көрсетілмеді); жарамды ештеңе қалмаса — 1 repair әрекеті, содан кейін `ValidationFailed`. URL-ді тек сервер құрады.

## 12. Тест қателерін AI арқылы талдау
Тек өз аяқталған attempt-і (бөтен → 404); дұрыс жауап snapshot-тан; барлығы дұрыс → AI шақырылмайды; ең көбі 15 қате сұрақ; кэш; partial UNIQUE арқылы параллель қорғаныс; қайта талдау ≤ 2; сәтсіздікте оқытушы түсіндірмелері көрінеді; AI бағаны/XP-ті өзгертпейді. Тесттер: `ErrorAnalysis_*` (9); E2E 5–11; скриншот 03.

## 13. AI материал ұсынысы және «Жүйелік ұсыным»
Серверлік кандидаттар (`LearningInsightsService`, ≤ 12) → AI 3–5 таңдайды. Күйлер: Active / Opened / Completed / Dismissed / Expired (TTL 72 сағ, архив, тіркелу жойылуы). Fallback (AI өшірулі, келісім жоқ, provider қатесі) — «AI емес» белгісімен. Тесттер: `Recommendations_*` (4); E2E 12–14, 21; скриншоттар 05, 06, 10.

## 14. AI Tutor
Сұхбаттар (жасау, атау, өшіру), хабарлама ≤ 2000 таңба, соңғы 10 хабарлама, рөлдерді тек сервер қояды, белсенді тест кезінде жабық, «Тоқтату» (AbortController → `RequestAborted`), «Қайта жіберу», көшіру, ұсынылған сұрақтар, Ctrl+Enter. Тесттер: `Tutor_*` (3), `TutorAnswer_IsHtmlEncoded`; E2E 15–18; скриншоттар 07, 08, 13.

## 15. 7 күндік оқу жоспары
15/30/60/90 минут; әр күн ≤ таңдалған шек (сервер қысқартады); тек курс кандидаттары; прогресс `ResourceProgress`-тен есептеледі; XP жоқ. Тест: `StudyPlan_ValidatesDaysMinutesAndIds`; E2E 19; скриншоттар 09, 16.

## 16. Student dashboard интеграциясы
«AI көмекші» блогы: AI/жүйелік ұсыныстар, әлсіз тақырыптар, соңғы талдау, жоспар прогресі, Tutor сілтемесі. Dashboard ашылғанда AI **шақырылмайды** (`Dashboard_And_AiPages_DoNotCallProvider`, E2E 12). Тест нәтижесі бетінде `.ai-cta` панелі (скриншот 02).

## 17. Teacher — «Оқу қиындықтары»
`TeacherDifficultyService`: соңғы 90 күндегі ең көп қате тақырыптар мен сұрақтар, қате саны бойынша бөлу — тек DB агрегаты, AI емес. Оқытушы студенттердің AI чаттарын/талдауларын көрмейді. E2E 22; скриншот 11.

## 18. Admin — AI мониторинг
Конфигурация күйі (кілт мәні көрсетілмейді — «бапталған»), сұраныстар, сәтті/сәтсіз, кэш, токендер, орташа ұзақтық, функция бойынша кесте, соңғы қателер (тек санат), «Provider тексерісі» (health check). Тест: `AdminAiPage_ShowsAggregatesWithoutKeyOrContent`; E2E 23; скриншот 12.

## 19. Қауіпсіз рендеринг (XSS)
AI мәтіні `LessonContentParser` + `_AiText`/`_AiInline` арқылы: абзац, тізім, тақырып, код блогы, `**қалың**`, `` `код` `` — барлығы Razor encode; `@Html.Raw` жоқ; CSP `script-src 'self'`. Тесттер: `TutorAnswer_IsHtmlEncoded`, `InlineText_SplitsBoldAndCode_WithoutInterpretingHtml`; E2E 17 (`<script>`/`<img onerror>` орындалмады).

## 20. Жаңа және өзгертілген Entity модельдері
Жаңа: `AiConversation`, `AiMessage`, `AiStudyPlan`, `AiStudyPlanItem`, `AiUsageLog`, `AiEnums`. Өзгертілген: `AiAnalysis` (күй, модель, prompt нұсқасы, кэш кілті, токендер), `Recommendation` (`ResourceId`, күй, басымдық, мақсат, TTL, batch), `UserProfile` (`AiConsentAt`, `AiConsentVersion`).

## 21. Database schema және migration
`20261207220611_Phase03ArtificialIntelligence`: 5 жаңа кесте, partial UNIQUE `UX_AiAnalyses_ActiveCacheKey`, FK `Recommendations.ResourceId` (SetNull). Ескі жолдар `Expired` болып белгіленді (ескі деректер белсенді AI нәтижесі ретінде көрсетілмейді). Dev DB-ға `sqlite3 .backup`-тан кейін қолданылды: `integrity_check = ok`, пайдаланушылар 3, курстар 6, жетістіктер 17, материалдар 36 — өзгерген жоқ. `has-pending-model-changes` → жоқ. Backfill жасалмады (қажет емес). Backup Git-ке қосылмаған. Толығырақ: [database.md](database.md).

## 22. Security verification
| Тексеріс | Нәтиже | Дәлел |
|---|---|---|
| API кілті кодта/конфигте/frontend-те жоқ | ✓ | secret audit (grep), `appsettings*.json` |
| Endpoint ауыстыру (SSRF) | ✓ | `EndpointManipulation_*` (4), `LoopbackEndpoint_*` |
| IDOR | ✓ (404) | `ForeignResources_AreNotFound_ViaHttp`, E2E 20 |
| CSRF | ✓ | `AiPosts_RequireAntiforgeryToken` |
| Рөлдер | ✓ | `CrossRole_AccessIsDenied` |
| Prompt injection | Шектеулі қорғаныс (толық жою мүмкін емес) | `Body_NeverForwardsClientSystemRole_AsSystem`, smoke `prompt-injection` (mock) |
| XSS | ✓ | 19-бөлім |
| Жеке деректер provider-ге | Жіберілмейді | `ErrorAnalysis_Context_UsesSnapshotAndContainsNoPersonalData`, E2E PII = 0 |
| Abuse / шығын | ✓ | `AiQuotaTests` |
| AI баға/XP өзгертуі | Мүмкін емес | `..._AndDoesNotChangeScoreOrXp` |
| Осал пакеттер | Жоқ | `dotnet list package --vulnerable` |
Толығырақ: [ai-security-privacy.md](ai-security-privacy.md), [security.md](security.md).

## 23. Debug және Release build нәтижелері
`dotnet build` Debug және Release: **0 warning, 0 error**. `git diff --check` таза (тек CRLF ескертпелері).

## 24. Бұрынғы және жаңа тесттер саны
| | Саны | Нәтиже |
|---|---|---|
| Phase 01 | 63 | өтті, өзгертілмеді |
| Phase 02 | 47 | өтті, өзгертілмеді |
| Phase 03 (`AiProviderTests` 24, `AiFeatureTests` 24, `AiSecurityTests` 7, `AiQuotaTests` 4, `AiDisabledTests` 1) | 60 | өтті |
| **Барлығы** (Debug және Release) | **170** | **170 passed, 0 failed, 0 skipped** |
AI тесттері fake provider / mocked `HttpMessageHandler` арқылы — нақты API шақырылмайды.

## 25. Нақты Groq smoke test
`dotnet run -- --ai-smoke` құралы дайын (health, error-analysis, recommendation, study-plan, tutor, prompt-injection; тек синтетикалық деректер; DB-ға жазбайды).
- Кілтсіз: `SKIPPED … exit 2` — тексерілді.
- Mock серверге қарсы: 6/6 PASS — бұл тек құралдың өзін тексереді, **нақты Groq-тың жұмысын дәлелдемейді**.
- **Нақты Groq: UNVERIFIED** (API кілті берілмеген; кілт ойдан шығарылмады).

## 26. Browser E2E нәтижелері (Phase 03)
`tools/browser-e2e/phase03.mjs`, Testing ортасы, таза уақытша база, жергілікті mock Groq (`mock-groq.mjs`, 127.0.0.1, жауаптарда `[MOCK]` белгісі): **28 қадам, 59/59 тексеріс, PROBLEMS: жоқ**. Нақты `GroqAiProvider` коды (HTTP, Bearer, schema, retry, parse) іске қосылды. Mock бақылауы: 12 сұраныс, `unauthorized=0`, PII = 0. E2E 6 нақты UI қатесін тапты, барлығы түзетілді ([ai-testing.md](ai-testing.md)).

## 27. Phase 01 / Phase 02 регрессиясы
Development ортасы, бос уақытша база: `run.mjs` → 27 қадам, PROBLEMS жоқ; `phase02.mjs` → 35 қадам, 38/38. JS/console қатесі және 5xx жоқ.

## 28. Скриншоттар
`docs/screenshots/phase-03/01–17` (келісім, тест нәтижесі CTA, талдау, dashboard, жүйелік/AI ұсыныстар, Tutor жауабы мен «Тоқтату», жоспар, provider қатесі + fallback, Teacher қиындықтары, Admin мониторинг, mobile dark ×4, AI hub). Mock жауаптары `[MOCK]` және `mock/gpt-oss-e2e` модель атауымен көрінеді — нақты AI ретінде көрсетілмейді. Скриншоттарда credentials жоқ.

## 29. Құжаттама
Жаңа: [ai-architecture.md](ai-architecture.md), [ai-setup.md](ai-setup.md), [ai-features.md](ai-features.md), [ai-security-privacy.md](ai-security-privacy.md), [ai-testing.md](ai-testing.md), осы есеп, [phase-04-handoff.md](phase-04-handoff.md). Жаңартылған: README, architecture, database, security, testing, setup, mvp-scope, implementation-status.

## 30. Жаңа және өзгертілген маңызды файлдар
- Жаңа: `Options/AiOptions.cs`, `Models/AI/*`, `Services/AI/**`, `Services/Analytics/TeacherDifficultyService.cs`, `Infrastructure/AiSmokeTest.cs`, Student `AiController`/`TutorController`, Admin `AiController`, `Areas/Student/Views/{Ai,Tutor}/**`, `Areas/Admin/Views/Ai/**`, `ViewModels/AI/**`, `Views/Shared/{_AiText,_AiInline}.cshtml`, `wwwroot/js/ai.js`, migration, `Tests/Ai*.cs`, `Tests/Infrastructure/AiTestKit.cs`, `tools/browser-e2e/{mock-groq,phase03}.mjs`.
- Өзгертілген: `Program.cs`, `Qadam.csproj` (`InternalsVisibleTo`), `appsettings*.json`, `ApplicationDbContext`, `StartupTasks`, Student/Teacher dashboard контроллерлері мен View-лері, `Tests/Result.cshtml`, `_DashboardLayout`, `_Icon`, `_ViewImports`, `Home/Assistant.cshtml`, `app.css`.
Толық тізім: [implementation-status.md](implementation-status.md).

## 31. Қалған кемшіліктер және UNVERIFIED тармақтар
1. **Нақты Groq API-мен тексеріс — UNVERIFIED** (кілт жоқ). Нақты модельдің strict schema-ны ұстануы, қазақ тіліндегі жауап сапасы, нақты кідіріс пен токен шығыны тексерілмеген.
2. Streaming жоқ (толық жауап + «Тоқтату»).
3. Тек Groq provider; квота бір инстанстық SQLite үшін.
4. Prompt injection толық жойылмайды (авторизация + құралсыз AI + шығыс валидациясы арқылы шектелген); Tutor мәтіні мазмұны бойынша тексерілмейді.
5. Курс санаттарын басқаратын UI жоқ.
6. Safari/Firefox, нақты мобильді құрылғылар, screen reader, жүктеме — UNVERIFIED.
7. Groq-тың деректер саясаты — сыртқы тарап; production алдында құқықтық тексеріс қажет.

## 32. Phase 03 Acceptance Criteria
| # | Критерий | Күйі | Дәлел |
|---|---|---|---|
| 1 | Groq provider интеграциясы | COMPLETE (mock) | `AiProviderTests` (24), E2E |
| 2 | Нақты Groq-пен жұмыс расталған | **UNVERIFIED** | 25-бөлім |
| 3 | API кілті тек серверде, кодта жоқ | COMPLETE | 5, 22-бөлімдер |
| 4 | Тест қателерін талдау | COMPLETE (mock) | 12-бөлім |
| 5 | Материал ұсынысы + fallback | COMPLETE (mock) | 13-бөлім |
| 6 | AI Tutor | COMPLETE (mock) | 14-бөлім |
| 7 | 7 күндік жоспар | COMPLETE (mock) | 15-бөлім |
| 8 | Квота, лимиттер, usage журналы | COMPLETE | 6–7-бөлімдер |
| 9 | Келісім | COMPLETE | 8-бөлім |
| 10 | Жеке деректер жіберілмейді | COMPLETE | 9-бөлім |
| 11 | Шығыс валидациясы, hallucination | COMPLETE | 11-бөлім |
| 12 | XSS, IDOR, CSRF, рөлдер | COMPLETE | 19, 22-бөлімдер |
| 13 | AI баға/XP өзгертпейді | COMPLETE | 12-бөлім |
| 14 | Dashboard AI шақырмайды | COMPLETE | 16-бөлім |
| 15 | Teacher оқу қиындықтары | COMPLETE | 17-бөлім |
| 16 | Admin мониторинг + health check | COMPLETE (mock) | 18-бөлім |
| 17 | AI-сыз деградация | COMPLETE | `AiDisabledTests` |
| 18 | Migration деректерді жоғалтпай | COMPLETE | 21-бөлім |
| 19 | Бұрынғы 110 тест өтеді | COMPLETE | 24-бөлім |
| 20 | Жаңа тесттер өтеді | COMPLETE | 60/60 |
| 21 | Debug/Release 0 warning | COMPLETE | 23-бөлім |
| 22 | Browser E2E + Phase 01/02 регрессия | COMPLETE (mock) | 26–27-бөлімдер |
| 23 | Скриншоттар | COMPLETE | 28-бөлім |
| 24 | Құжаттама | COMPLETE | 29-бөлім |
| 25 | Phase 04 handoff | COMPLETE | [phase-04-handoff.md](phase-04-handoff.md) |

## 33. Дайындық пайызы және университет тапсырмасына сәйкестік
**Дайындық:** 24/25 критерий COMPLETE, 1 UNVERIFIED (нақты Groq) → **96%**. Кілтпен `--ai-smoke` PASS болса — 100%.

**Университет тапсырмасына сәйкестік** (Phase 01/02 әдісі — үш топтың орташа мәні). AI модулі мен «AI қателерді талдайды» қадамы код және mock деңгейінде толық жұмыс істейді, бірақ нақты AI-мен расталмағандықтан әділ түрде **PARTIAL (0.5)** деп есептелді:
| Топ | Phase 02 | Phase 03 есебі | Phase 03 |
|---|---|---|---|
| 9 міндетті модуль | 8 / 9 = 89% | 8 COMPLETE + AI PARTIAL → 8.5 / 9 | **94%** |
| 5 міндетті есеп | 5 / 5 = 100% | 5 / 5 | **100%** |
| Қорғау сценарийі (7 қадам) | 6 / 7 = 86% | 6 COMPLETE + «AI қателерді талдайды» PARTIAL → 6.5 / 7 | **93%** |
| **Орташа** | **≈ 92%** | (94.4 + 100 + 92.9) / 3 | **≈ 96%** |
Live smoke PASS болғаннан кейін екі PARTIAL тармақ COMPLETE-ке ауысады → 100%.

## 34. Phase 04-ке өту және қорытынды
Phase 04 (UI/UX redesign) үшін толық интерфейс тізімі, CSS/JS кластары, сақталуы тиіс инварианттар мен UX мәселелері: [phase-04-handoff.md](phase-04-handoff.md). Redesign басталған жоқ.

Phase 03-ті жабу үшін қалған жалғыз қадам:
```bash
cd Qadam
dotnet user-secrets set "Ai:ApiKey" "<groq-кілті>"
dotnet run -- --ai-smoke     # күтілетін нәтиже: 6/6 PASS, exit 0
```

**PHASE 03 INCOMPLETE** — барлық код, тест, E2E және құжаттама дайын; нақты Groq API-мен тексеріс жүргізілмегендіктен (кілт жоқ) кезең толық аяқталды деп белгіленбейді.
