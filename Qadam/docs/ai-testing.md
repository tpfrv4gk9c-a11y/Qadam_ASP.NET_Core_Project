# AI тестілеу

> Маңызды: автоматты тесттер мен браузер E2E **нақты Groq-ты шақырмайды**. Олар fake provider (xUnit) және жергілікті
> mock Groq-compatible сервер (E2E) арқылы жүреді. Нақты Groq-пен тексеріс — тек `--ai-smoke` (кілт қажет).

## 1. Автоматты тесттер (xUnit) — 60 жаңа тест
```bash
cd Qadam
dotnet test Qadam.slnx -c Release                       # барлығы: 170
dotnet test Tests/Qadam.Tests.csproj --filter "FullyQualifiedName~Ai"   # тек AI: 60
```
| Класс | Саны | Не тексереді |
|---|---|---|
| `AiProviderTests` | 24 | `GroqAiProvider` mocked `HttpMessageHandler` арқылы: сәтті жауап (content, usage, model, `x_groq.id`, Bearer, endpoint), body (`max_completion_tokens`, `include_reasoning=false`, strict `json_schema`/`json_object`), рөл қорғанысы, 401/403/404/400/413, 5xx retry және шегі, 429 + Retry-After, желі қатесі, timeout, caller cancellation, жарамсыз JSON/truncated/бос жауап, usage жоқ → белгісіз, 1 MB шегі, endpoint manipulation (4), loopback тек Testing-те, кілт жоқ, prompt schema-лардың strict үйлесімділігі |
| `AiFeatureTests` | 24 | Нақты DI + SQLite + fake provider: талдау (барлығы дұрыс → AI жоқ, hallucinated ID, баға/XP өзгермейді, snapshot, жеке дерек жоқ, кэш, иелік, repair, provider қатесі, параллель сұраныс, қайта талдау лимиті), келісім, ұсыныстар (тек кандидаттар, кэш/open/dismiss/иелік/Completed, архив → Expired, fallback), Tutor (тарих, рөлдер, иелік, жою, ұзындық, белсенді тест, соңғы N, retry), оқу жоспары, валидатор (4 + 1), inline рендеринг |
| `AiSecurityTests` | 7 | HTTP деңгейі: CSRF, IDOR (404), рөлдер, XSS encode, dashboard/AI беттері AI шақырмайды, толық HTTP ағыны (келісім → талдау → ұсыныс → Tutor, ашық redirect жоқ), Admin беті (кілт/мазмұн жоқ, health check) |
| `AiQuotaTests` | 4 | Төмен лимиттер: студент параллельдігі, минуттық, provider-ге жетпеген сұраныс есептелмейді, күндік лимит пен токен бюджеті DB-да, жалпы параллельдік (5 параллель → 2), stale Pending → Expired |
| `AiDisabledTests` | 1 | Кілт жоқ: барлық бет ашылады, «AI қолжетімсіз», жүйелік ұсыным, AI әрекеттері бас тартылады, журнал/хабарлама жазылмайды |

Инфрақұрылым: `Tests/Infrastructure/AiTestKit.cs` — `FakeAiProvider` (тек тестте; нақты AI ретінде еш жерде көрсетілмейді), `AiWebFactory` (Testing, жалған тест кілті), `AiSeed` (синтетикалық курс/тест), `StubHandler`.
Бұрынғы 110 тест өзгертілмеді (тек `Qadam.csproj`-қа `InternalsVisibleTo` қосылды).

## 2. Браузер E2E (mock provider) — `tools/browser-e2e/phase03.mjs`
Нақты `GroqAiProvider` коды (HTTP, Bearer, JSON schema, retry, parse) жергілікті mock серверге қарсы жұмыс істейді. Mock жауаптарында `[MOCK]` белгісі және `mock/gpt-oss-e2e` модель атауы — скриншоттарда нақты AI деп көрсетілмейді.
```bash
# 1) Mock (тек 127.0.0.1)
cd Qadam/tools/browser-e2e && npm install
MOCK_GROQ_KEY=<кез келген тест мәні> node mock-groq.mjs
# 2) Қосымша: Testing ортасы, бос уақытша база
cd Qadam
ASPNETCORE_ENVIRONMENT=Testing ConnectionStrings__DefaultConnection="Data Source=<temp>/qadam-e2e.db" \
Database__ApplyMigrationsOnStartup=true Bootstrap__AdminEmail=<admin> Bootstrap__AdminPassword=<құпиясөз> \
Ai__Enabled=true Ai__ApiKey=<сол тест мәні> Ai__BaseUrl=http://127.0.0.1:5998/openai/v1/ Ai__AllowLocalhostForTesting=true \
Ai__MaxRequestsPerDay=200 Ai__MaxRequestsPerMinute=60 Ai__EndpointRequestsPerMinute=200 Security__AuthRateLimitPermits=200 \
dotnet run --no-launch-profile --urls http://localhost:5299
# Testing ортасында Development seed жоқ: курс санатын уақытша базаға қолмен қосыңыз (CourseCategories, 1–2 жол).
# 3) Сценарий
QADAM_E2E_ADMIN_EMAIL=<admin> QADAM_E2E_ADMIN_PASSWORD=<құпиясөз> MOCK_GROQ_KEY=<тест мәні> \
QADAM_SHOTS_DIR=../../docs/screenshots/phase-03 node phase03.mjs
```
Нәтиже (2026-12-08): **28 қадам, 59/59 тексеріс, PROBLEMS: жоқ.** Mock бақылауы: 12 сұраныс (талдау 1, ұсыныс 4 — оның 3-і 503 retry, tutor 5 — оның 1-і тоқтатылған, жоспар 1, health 1), `unauthorized=0`, email сәйкестігі 0, әр сұраныста system prompt бірінші.

Сценарий: келісімсіз AI жоқ → келісім → талдау (AI белгісі, сервер құрған сілтемелер, 999999 көрсетілмеді) → кэш → қатесіз тест → dashboard (AI шақырылмайды) → жүйелік → AI ұсыныстар → ашу/жабу → Tutor (ұсынылған сұрақ, код блогы, көшіру, `**қалың**`, Ctrl+Enter, атау, XSS, тоқтату, қайта жіберу) → 7 күндік жоспар (≤ 30 мин) → IDOR 404 → 503 + retry + fallback → оқытушы «Оқу қиындықтары» → Admin мониторинг + health → mobile 390px dark (overflow 0) → келісімді қайтару → сұхбатты өшіру → mock аудиті.

E2E тапқан және түзетілген нақты қателер: Tutor-дағы `_AiNotice` partial жолы (HTTP 500), «Тоқтату» батырмасы әрқашан көрінетін (`.btn` `hidden`-ді басып тұрған), код блогының «Көшіру» батырмасын тіл белгісі жауып тұрған, `**қалың**` мәтін жұлдызшамен көрсетілетін, ашылған ұсыныс күйі түсініксіз, Tutor тізіміндегі атау мен күн бірігіп кететін.

Скриншоттар: `docs/screenshots/phase-03/01–17`.

## 3. Phase 01 / Phase 02 регрессиясы
Development ортасы, бос уақытша база: `run.mjs` → 27 қадам, PROBLEMS жоқ; `phase02.mjs` → 35 қадам, 38/38 тексеріс, PROBLEMS жоқ.

## 4. Нақты Groq smoke test
```bash
cd Qadam && dotnet user-secrets set "Ai:ApiKey" "<groq-кілті>" && dotnet run -- --ai-smoke
```
Тек синтетикалық деректер (нақты студент деректері жоқ), DB-ға жазбайды.
**Күйі: UNVERIFIED** — осы ортада Groq API кілті жоқ. Кілтсіз іске қосу `SKIPPED ... exit 2` береді (тексерілді). Smoke құралының өзі mock provider-ге қарсы тексерілді: 6/6 PASS — бұл нақты Groq-тың жұмысын **дәлелдемейді**.
