# Qadam — ASP.NET Core MVC

Qadam — бағдарламалауды қазақ тілінде үйретуге арналған білім беру платформасы (LMS).
Жоба ASP.NET Core MVC негізіндегі модульдік монолит ретінде жасалған.

**Ағымдағы күй:** Phase 01 (Foundation & Core LMS) аяқталды — толық есеп: [docs/phase-01-report.md](docs/phase-01-report.md).
Phase 02 (геймификация, аналитика) және Phase 03 (AI) әлі іске асырылмаған — [docs/mvp-scope.md](docs/mvp-scope.md).

## Технологиялар
- .NET 10 (SDK 10.0.401, `global.json`), ASP.NET Core MVC + Areas (Student / Teacher / Admin)
- Entity Framework Core 10 + SQLite, ASP.NET Core Identity (рөлдер: Student, Teacher, Admin)
- Vanilla JS + CSS (front-end фреймворксіз), xUnit integration/unit тесттері

## Дайын функционалдар (Phase 01)
- **Identity:** тіркелу (тек Student), кіру/шығу, lockout, rate limit, профиль, құпиясөзді ауыстыру; Admin Teacher құрады, пайдаланушыны бұғаттайды (белсенді сессия жойылады).
- **Teacher:** курс → тақырып → материал (мәтін, код, видео/құжат/сілтеме) CRUD, ретін ауыстыру, draft/жариялау/архив; тест (single-choice, true/false, өту пайызы, уақыт шегі); тапсырма (мерзім, макс. балл); бағалау + пікір + қайта тапсыру; студенттер прогресі.
- **Student:** каталог (іздеу/сүзгі/сұрыптау/беттеу), enrollment, сабақ көру (алдыңғы/келесі), аяқтау, серверлік прогресс; тест (snapshot, уақыт шегі, тарих); тапсырма (мәтін/код/repository URL, revision тарихы).
- **Admin:** пайдаланушылар, Teacher құру, бұғаттау/ашу, курс модерациясы, жүйе статистикасы.
- **Dashboard-тар** үш рөлге — тек нақты DB деректері. Геймификация мен AI беттері — адал "Phase 02/03" placeholder, жалған XP/чат жоқ.

## Жүйелік талаптар
- Windows / Linux / macOS, .NET SDK 10.0.401 (`global.json`)
- SQLite (бөлек орнату қажет емес — провайдер NuGet арқылы келеді)
- Міндетті емес: Node.js 20+ және Google Chrome (браузер E2E үшін)

## Жылдам іске қосу (Development)
```bash
cd Qadam
dotnet tool restore
dotnet restore
# Құпиясөздер тек user-secrets немесе environment variables арқылы беріледі:
dotnet user-secrets init
dotnet user-secrets set "Bootstrap:AdminEmail" "admin@qadam.local"
dotnet user-secrets set "Bootstrap:AdminPassword" "<күшті-құпиясөз>"
dotnet user-secrets set "Seed:TeacherPassword" "<күшті-құпиясөз>"
dotnet run
```
Development режимінде қосымша migration-дарды автоматты қолданады және demo контентті (6 курс) жүктейді.
Migration-ды қолмен қолдану (Production немесе автоматты қолдану өшірулі болса): `dotnet ef database update`.
Demo оқытушы: `teacher@qadam.local` (құпиясөзі — `Seed:TeacherPassword`). Admin тек `Bootstrap:*` конфигурациясы арқылы құрылады.
Толығырақ: [docs/setup.md](docs/setup.md).

## Тесттер
```bash
cd Qadam
dotnet test Qadam.slnx -c Release
```
63 тест (бастапқы 16 + жаңа 47), әрқайсысы оқшауланған SQLite базасында орындалады. Нақты браузердегі сценарий:
[tools/browser-e2e](tools/browser-e2e/run.mjs). Толығырақ: [docs/testing.md](docs/testing.md).

## Қазіргі шектеулер
- Email растау, құпиясөзді email арқылы қалпына келтіру, 2FA, файл жүктеу жоқ.
- XP/жетістіктер/талдау (Phase 02) және AI ұсыныстары/қателерді талдау (Phase 03) әлі іске асырылмаған.
- SQLite — бір серверлік орнатуға арналған; каталог іздеуі кирилл әріптерінде регистрге сезімтал.
- Уақыт (мерзім) UTC бойынша көрсетіледі.

## Құжаттама
| Құжат | Мазмұны |
|---|---|
| [architecture.md](docs/architecture.md) | Модульдер, қабаттар, сұраныс ағыны, негізгі шешімдер |
| [database.md](docs/database.md) | ER-диаграмма, кестелер, индекстер, migration-дар |
| [setup.md](docs/setup.md) | Орнату, конфигурация, production бойынша ескертпелер |
| [security.md](docs/security.md) | Аутентификация, авторизация, CSRF, headers, шектеулер |
| [testing.md](docs/testing.md) | Тест стратегиясы, тізімі, E2E |
| [mvp-scope.md](docs/mvp-scope.md) | Phase 01 / 02 / 03 шекаралары |
| [implementation-status.md](docs/implementation-status.md) | Функциялар бойынша нақты күй |
| [phase-01-report.md](docs/phase-01-report.md) | Phase 01 қорытынды есебі |
| [phase-02-handoff.md](docs/phase-02-handoff.md) | Phase 02-ге өту нұсқаулығы |
