# Тестілеу

## Іске қосу
```bash
cd Qadam
dotnet test Qadam.slnx -c Release
```
Соңғы нәтиже (Phase 03-тен кейін, 2026-12-08, Debug және Release): **170 өтті / 0 құлады / 0 өткізілді**, build: 0 warning, 0 error. Phase 01 (63) және Phase 02 (47) тесттері өзгертілмеген және өтеді; Phase 03 — 60 жаңа тест.

## Оқшаулау
- Ешбір тест dev/prod базасына тимейді.
- Сервис тесттері — `TestDatabase`: in-memory SQLite (`DataSource=:memory:`), `Migrate()` арқылы нақты migration-дармен құрылады.
- Параллельдік тесті — `FileTestDatabase`: уақытша файлдық SQLite (бірнеше connection қажет).
- Phase 02 сервис тесттері — `GamificationKit` (`Tests/Infrastructure`): сервистерді DI-сыз нақты конфигурациямен құрастырады; уақыт `ManualTime` (`TimeProvider`) арқылы басқарылады.
- HTTP integration тесттері — `QadamWebFactory` (`WebApplicationFactory<Program>`): әр factory өз уақытша `qadam-test-{guid}.db` файлын қолданады, соңында өшіреді. Ортасы `Testing`, startup tasks өшірулі.
- `SeededWebFactory` — Development ортасы + migration + толық seed (seed/bootstrap тексерісі үшін; құпиясөздер тек осы тест конфигурациясында).

## Тесттер тізімі
### Бастапқы 16 тест (Codex, өзгертілмеген)
| Класс | Тесттер |
|---|---|
| `AssignmentServiceTests` (3) | Жіберу + иесі бағалау; бөтен оқытушы бағалай алмайды, жарамсыз балл; revision-сыз қайта жіберу тыйым |
| `AuthenticationIntegrationTests` (3) | Ашық тіркелу тек Student + қайталанған email; antiforgery-сыз POST; анонимді Teacher dashboard → login |
| `DatabaseConstraintTests` (4) | Қайталанған жетістік / аналитика оқиғасы / enrollment / прогресс DB деңгейінде тыйым |
| `ProgressServiceTests` (2) | Аяқтау idempotent + прогресс; жарияланған материалсыз курс 0% |
| `TestServiceTests` (4) | Басқа сұрақтың нұсқасы; қайталанған submit сол нәтиже; мерзімі өткен әрекет; серверлік бағалау + snapshot |

### Жаңа 47 тест
| Класс | Не тексереді |
|---|---|
| `TestIntegrityTests` (8) | Басталған әрекетке тестті өзгерту әсер етпейді (snapshot); аяқталған тарих өзгермейді; **6 параллель submit → 1 нәтиже, 1 оқиға**; қайталанған submit — бір оқиға; Draft тест / тіркелмеген студент; бөтен сұрақ ID; бөтен студенттің әрекеті; екі рет Start → бір әрекет |
| `LearningAndAssignmentTests` (13, theory жағдайларымен) | Enrollment idempotent; жарияланбаған курс; draft тақырыптағы материал; прогресс есебі (33.33%); тіркелмеген студент; revision ағыны; қайта бағалау оқиғаны қайталамайды; жарамсыз балл (−1, 101); мерзім өтті / қауіпті URL / бос жауап / draft тапсырма; тіркелмеген жіберу; сабақ парсері |
| `SecurityIntegrationTests` (15, theory жағдайларымен) | Біртұтас login қатесі; lockout; рөлді формадан беру мүмкін емес; сыртқы ReturnUrl (3 нұсқа) / жергілікті ReturnUrl; бөтен курсты басқару; draft/archived контент ID арқылы; студенттер оқшауланған; Admin аймағы + Teacher құру; бұғатталған пайдаланушының сессиясы жойылады; CSRF; security headers; бизнес-қате HTTP 500 емес |
| `ManagementIntegrationTests` (6) | Профильді өзгерту + құпиясөзді ауыстыру (ескісі жарамсыз); тақырып/материал ретін ауыстыру, тақырыпты өңдеу, материалды архивтеу, бөтен оқытушыға 404; draft тестте сұрақты өңдеу/өшіру, жарияланғанда өшірілмейді; `MaxScore` қойылған бағадан төмендемейді; Admin курсты архивтейді (каталогтан жоғалады, аудит оқиғасы) және пайдаланушыны бұғаттап/ашады; каталог іздеу, сұрыптау, draft жасыру, беттеуді қысу, деңгей сүзгісі |
| `RateLimitTests` (1) | Login POST лимиттен асқанда HTTP 429, GET беттері қолжетімді (бөлек factory, лимит = 3) |
| `SeedAndBootstrapTests` (3) | Seed көлемі 6/18/36/12/60/6 және idempotent; контент мағыналы (шаблон жоқ, әр сұрақта бір дұрыс жауап); Admin/Teacher кіре алады |
| `EndToEndFlowTests` (1) | Толық 24 қадамды сценарий нақты HTTP pipeline арқылы (cookie, antiforgery, redirect): Admin → Teacher құру → курс/тақырып/материал/тест/тапсырма → жариялау → Student тіркелу → каталог → enrollment → сабақ → аяқтау → тест → нәтиже → тапсырма → бағалау → dashboard-тар → аналитика оқиғалары |

### Phase 02: жаңа 47 тест
| Класс | Не тексереді |
|---|---|
| `GamificationTests` (21, оның 5-і деңгей формуласының theory жағдайлары) | Материал XP бір рет + бастапқы уақыт; курс аяқтау бір рет + 50 XP; міндетті материалсыз курс аяқталмайды; өтпеген тест 0, алғаш өту 30, қайта өту 0; тапсырма XP тек студентке, тек алғашқы ≥ 60% қорытынды бағада, қайта бағалау ledger-ді өзгертпейді; сома ledger-ге көшіріледі; ledger immutable; DB қайталанған марапатты қабылдамайды; streak уақыт белдеуі; каталог sync idempotent (17); жетістіктер нақты деректерден бір рет, XP бермейді; хабарламалар бір рет; level-up бір рет; XP тарихы сүзгілері және иесі бойынша |
| `LeaderboardAndReconciliationTests` (7) | Рейтинг: тек opt-in белсенді студенттер, тұрақты tie-break, email жоқ; апта/курс аясы; баптау әдепкі өшірулі, email-бүркеншік ат қабылданбайды; reconciliation бастапқы уақытпен, idempotent; мазмұн кейін өзгерсе курс аяқтауы ойдан шығарылмайды; revision/төмен баға еленеді |
| `GamificationConcurrencyTests` (4, файлдық SQLite) | Параллель материал аяқтау → XP және курс аяқтау дәл бір рет; әртүрлі attempt-терді параллель өту → тест XP бір рет; параллель бағалау → тапсырма XP бір рет студентке; параллель жетістік бағалау + reconciliation қайталамайды |
| `AnalyticsReportTests` (9) | Нөлдік бөлгіш; CSV BOM/escaping/formula injection; CSV жол шегі; оқытушылар арасында оқшаулау; аяқтау % және орташа прогресс; тест нәтижелері snapshot бойынша + сұрақ қателері; белсенділікте тек студент әрекеттері; жиынтықта студенттер DISTINCT; heatmap дүйсенбіден |
| `Phase02IntegrationTests` (6, HTTP pipeline) | Student беттері 200 + HTTP арқылы XP (қайталанған POST қайталамайды, жарамсыз сүзгілер 500 емес); жетістік хабарламасы бір рет; рейтинг баптауы CSRF талап етеді, over-posting еленеді; оқытушы есептері өз курсына 200, бөтенге 404 (бет + CSV), CSV қауіпсіз; рөлдік қорғаныс; Admin тұтастық беті және idempotent reconciliation (CSRF) |

## Браузердегі E2E (нақты Chrome)
Скрипт: [`tools/browser-e2e/run.mjs`](../tools/browser-e2e/run.mjs) (Playwright-core + жүйелік Chrome, headless).
```bash
# 1) Қосымшаны бөлек (уақытша) базамен қосыңыз — dev базаңыз өзгермейді:
ConnectionStrings__DefaultConnection="Data Source=/tmp/qadam-e2e.db" ASPNETCORE_ENVIRONMENT=Development \
Bootstrap__AdminEmail=admin@qadam.local Bootstrap__AdminPassword=<құпиясөз> \
dotnet run --urls http://localhost:5299
# 2) Сценарийді іске қосыңыз:
cd tools/browser-e2e && npm install
QADAM_E2E_ADMIN_EMAIL=admin@qadam.local QADAM_E2E_ADMIN_PASSWORD=<құпиясөз> node run.mjs
```
**2026-12-07 нәтижесі:** 27 қадам өтті; JS қатесі, console error, HTTP 5xx — **жоқ**. Тексерілгені:
- Admin → Teacher құру → logout; Teacher → курс, тақырып (`<details>` ашылып), материал, тест (single-choice + true/false), тапсырма, жариялау.
- Student тіркелу → іздеу → enrollment → сабақ → аяқтау (100%) → тест (100%, өтті) → тапсырма (`<script>` payload мәтін ретінде көрсетілді) → Teacher бағалау (9/10) → Student dashboard.
- Student Teacher аймағына кіре алмайды (AccessDenied).
- Desktop 1366×900 және mobile 390×844: мобильді мәзір `aria-expanded=true`, көлденең overflow 0px; dark theme `localStorage` арқылы сақталады.
Скриншоттар (барлығы осы нақты іске қосудан, 1366×900 немесе 390×844):

| Файл | Мазмұны |
|---|---|
| `docs/screenshots/01-admin-dashboard.png` | Admin dashboard |
| `docs/screenshots/02-admin-users.png` | Admin: Teacher құрылғаннан кейінгі пайдаланушылар |
| `docs/screenshots/03-teacher-courses.png` | Teacher: курстар тізімі |
| `docs/screenshots/04-teacher-content.png` | Teacher: тақырып/материал басқару |
| `docs/screenshots/05-teacher-test-manage.png` | Teacher: тест және сұрақтар |
| `docs/screenshots/06-student-dashboard-empty.png` | Student: бос dashboard (жаңа тіркелген) |
| `docs/screenshots/07-catalog-search.png` | Каталог: іздеу нәтижесі |
| `docs/screenshots/08-lesson-viewer.png` | Student: сабақ көру |
| `docs/screenshots/09-test-take.png` | Student: тест тапсыру (таймер) |
| `docs/screenshots/10-test-result.png` | Student: тест нәтижесі |
| `docs/screenshots/11-assignment-submitted.png` | Student: тапсырма жіберілді |
| `docs/screenshots/12-teacher-grading.png` | Teacher: бағалау, XSS payload мәтін ретінде |
| `docs/screenshots/13-student-dashboard.png` | Student: dashboard (100% прогресс, тест, баға) |
| `docs/screenshots/14-teacher-dashboard.png` | Teacher: dashboard |
| `docs/screenshots/15-mobile-home-light.png` | Mobile 390px: басты бет (light) |
| `docs/screenshots/16-mobile-menu-open.png` | Mobile: ашылған мәзір |
| `docs/screenshots/17-mobile-catalog-dark.png` | Mobile: каталог (dark) |
| `docs/screenshots/18-student-dashboard-dark.png` | Student dashboard (dark) |

## Phase 02 браузер E2E
Скрипт: [`tools/browser-e2e/phase02.mjs`](../tools/browser-e2e/phase02.mjs). Қосымшаны **бос уақытша базамен** қосыңыз (жоғарыдағыдай), содан кейін:
```bash
cd tools/browser-e2e && npm install
QADAM_E2E_ADMIN_EMAIL=<admin email> QADAM_E2E_ADMIN_PASSWORD=<құпиясөз> \
QADAM_BASE_URL=http://localhost:5299 QADAM_SHOTS_DIR=../../docs/screenshots/phase-02 node phase02.mjs
```
Сценарий бір базада бір рет іске қосылуға арналған (студент аттары тұрақты; қайталап іске қосу рейтингте қайталанған аттар береді).

**2026-12-07 нәтижесі (таза базада):** 35 қадам, **38/38 тексеріс OK**, JS қатесі / console error / HTTP 5xx — жоқ, тоқтатылған сұраныс (ERR_ABORTED) — 0, сервер логында `fail:` жоқ. Тексерілгені:
- Admin → Teacher → курс (2 міндетті материал, тест, тапсырма) → жариялау.
- Student: 0 XP → enrollment 0 → сабақты ашу 0 → аяқтау 10 (жетістік хабарламасы бір рет) → параллель қайта POST әлі 10 → курс аяқтау 70 → өтпеген тест 70 → өту 100 (level-up хабарламасы) → қайта өту 100 → тапсырма жіберу 100 → 50% + revision 100 → қорытынды баға 140.
- XP тарихы сүзгісі, жетістіктер (≥ 6 ашылған), екінші студент + бүркеншік атпен рейтинг (тек opt-in, email жоқ), курс рейтингі.
- Teacher: dashboard аналитикасы, 5 есеп, Chart.js жергілікті жүктелді, статус сүзгісі, heatmap, CSV (BOM, аты бар, email жоқ), бөтен курс → 404 (бет + CSV); Student → Teacher есептері AccessDenied.
- Admin: dashboard + ledger тұтастығы.
- Mobile 390×844 dark: dashboard, жетістіктер, рейтинг, XP тарихы, есептер — көлденең overflow 0px. Осы E2E мобильді **нақты қатені** тапты (sidebar мәзірі grid-ті 980px-ке созатын) — CSS-те түзетілді.

Phase 01 сценарийі (`run.mjs`) Phase 02 өзгерістерінен кейін қайта іске қосылды: **27 қадам, проблема жоқ** (скриншоттары уақытша бумаға, Phase 01 скриншоттары өзгертілмеді).

Скриншоттар (`docs/screenshots/phase-02/`, таза базадағы іске қосудан):

| Файл | Мазмұны |
|---|---|
| `01-student-dashboard-level1.png` | Student dashboard, 0 XP, 1-деңгей |
| `02-achievement-toast.png` | «Алғашқы қадам» хабарламасы |
| `03-level-up-toast.png` | «Жаңа деңгей: 2» хабарламасы |
| `04-student-dashboard-gamification.png` | Dashboard: деңгей, streak, келесі қадам |
| `05-xp-history.png` | XP тарихы |
| `06-achievements.png` | Жетістіктер |
| `07-leaderboard.png` | Рейтинг (барлық уақыт) |
| `08-leaderboard-course.png` | Курс рейтингі |
| `09-profile-gamification.png` | Профиль: XP, рейтинг баптауы |
| `10-teacher-dashboard-analytics.png` | Teacher dashboard аналитикасы |
| `11-report-summary.png` … `15-report-xp.png` | 5 есеп: жиынтық, прогресс, тесттер, белсенділік (heatmap), XP |
| `16-admin-dashboard.png` | Admin аналитикасы |
| `17-admin-ledger-integrity.png` | XP ledger тұтастығы |
| `18`–`21-mobile-dark-*.png` | Mobile 390px dark: dashboard, жетістіктер, рейтинг, есеп |
| `22-desktop-dark-report-summary.png` | Desktop dark: есептер жиынтығы |

## Phase 03: AI тесттері (60) және E2E
Толығырақ: [ai-testing.md](ai-testing.md). Қысқаша: `AiProviderTests` (24, mocked HttpMessageHandler), `AiFeatureTests` (24, fake provider + нақты DI/SQLite), `AiSecurityTests` (7), `AiQuotaTests` (4), `AiDisabledTests` (1).
Браузер E2E `phase03.mjs` — жергілікті mock Groq-compatible серверге қарсы (**нақты AI емес**): 28 қадам, 59/59 тексеріс; Phase 01 (`run.mjs`, 27 қадам) және Phase 02 (`phase02.mjs`, 38/38) регрессиясы өтті. Нақты Groq: `dotnet run -- --ai-smoke` — **UNVERIFIED** (кілт жоқ).

## Нақты dev базасында қолмен тексеру
Phase01Hardening migration-ы бар dev базаға қолданылды (алдын ала backup), seed шаблонды мәтіндерді ауыстырды, үш рөлмен кіріп 25+ бет HTTP арқылы ашылды — 500 жоқ, логта `fail:` жоқ.
Phase02GamificationAnalytics migration-ы да бар dev базаға backup-тан кейін қолданылды (деректер саны сақталды); таза базада `migrate → seed → 17 жетістік sync → reconcile (0)` тексерілді. `dotnet ef migrations has-pending-model-changes` — өзгеріс жоқ.

## Тексерілмегендер
- Safari/Firefox, нақты мобильді құрылғылар, screen reader — **UNVERIFIED** (Phase 02-де де тек Chromium/Chrome).
- Жүктеме (load) тесті — **UNVERIFIED**.
- Нақты Groq API (сапа, кешігу, нақты токен шығыны, rate limit әрекеті) — **UNVERIFIED** (API кілті жоқ).
