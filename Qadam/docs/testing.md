# Тестілеу

## Іске қосу
```bash
cd Qadam
dotnet test Qadam.slnx -c Release
```
Соңғы нәтиже (2026-12-07, Release): **63 өтті / 0 құлады / 0 өткізілді**, build: 0 warning, 0 error.

## Оқшаулау
- Ешбір тест dev/prod базасына тимейді.
- Сервис тесттері — `TestDatabase`: in-memory SQLite (`DataSource=:memory:`), `Migrate()` арқылы нақты migration-дармен құрылады.
- Параллельдік тесті — `FileTestDatabase`: уақытша файлдық SQLite (бірнеше connection қажет).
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

## Нақты dev базасында қолмен тексеру
Phase01Hardening migration-ы бар dev базаға қолданылды (алдын ала backup), seed шаблонды мәтіндерді ауыстырды, үш рөлмен кіріп 25+ бет HTTP арқылы ашылды — 500 жоқ, логта `fail:` жоқ.

## Тексерілмегендер
- Safari/Firefox, нақты мобильді құрылғылар, screen reader — **UNVERIFIED**.
- Жүктеме (load) тесті — **UNVERIFIED**.
