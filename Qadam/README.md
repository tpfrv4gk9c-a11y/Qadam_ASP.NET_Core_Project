# Qadam — ASP.NET Core MVC

Qadam — бағдарламалауды қазақ тілінде үйретуге арналған білім беру платформасы (LMS).
Жоба ASP.NET Core MVC негізіндегі модульдік монолит ретінде жасалған.

**Ағымдағы күй:** Phase 01 (Foundation & Core LMS) және Phase 02 (Gamification & Analytics) аяқталды — есептер: [phase-01-report.md](docs/phase-01-report.md), [phase-02-report.md](docs/phase-02-report.md).
Phase 03 (AI) әлі іске асырылмаған — [docs/phase-03-handoff.md](docs/phase-03-handoff.md), [docs/mvp-scope.md](docs/mvp-scope.md).

## Технологиялар
- .NET 10 (SDK 10.0.401, `global.json`), ASP.NET Core MVC + Areas (Student / Teacher / Admin)
- Entity Framework Core 10 + SQLite, ASP.NET Core Identity (рөлдер: Student, Teacher, Admin)
- Vanilla JS + CSS (front-end фреймворксіз), Chart.js 4.6.3 (жергілікті, `wwwroot/lib/chartjs`), xUnit integration/unit тесттері

## Дайын функционалдар (Phase 01)
- **Identity:** тіркелу (тек Student), кіру/шығу, lockout, rate limit, профиль, құпиясөзді ауыстыру; Admin Teacher құрады, пайдаланушыны бұғаттайды (белсенді сессия жойылады).
- **Teacher:** курс → тақырып → материал (мәтін, код, видео/құжат/сілтеме) CRUD, ретін ауыстыру, draft/жариялау/архив; тест (single-choice, true/false, өту пайызы, уақыт шегі); тапсырма (мерзім, макс. балл); бағалау + пікір + қайта тапсыру; студенттер прогресі.
- **Student:** каталог (іздеу/сүзгі/сұрыптау/беттеу), enrollment, сабақ көру (алдыңғы/келесі), аяқтау, серверлік прогресс; тест (snapshot, уақыт шегі, тарих); тапсырма (мәтін/код/repository URL, revision тарихы).
- **Admin:** пайдаланушылар, Teacher құру, бұғаттау/ашу, курс модерациясы, жүйе статистикасы.
- **Dashboard-тар** үш рөлге — тек нақты DB деректері. AI беті — адал "Phase 03" placeholder, жалған чат жоқ.

## Дайын функционалдар (Phase 02)
- **XP ledger:** материал +10, тесттен алғаш өту +30, тапсырма ≥ 60% (қорытынды баға) +40, курсты аяқтау +50 — тек серверде, бір рет, оқу әрекетімен бір транзакцияда; immutable `XpEvents`. Ережелер: [docs/xp-rules.md](docs/xp-rules.md).
- **Деңгей** `1 + floor(XP / 100)`, **17 жетістік**, **streak** (уақыт белдеуі бапталады), бір реттік хабарламалар.
- **Рейтинг:** барлық уақыт / апта / курс; тек өз келісімімен (әдепкі өшірулі), email көрсетілмейді.
- **Student:** dashboard (деңгей, streak, келесі қадам), «Жетістіктер», «XP тарихы» (сүзгі, беттеу), «Рейтинг», профиль.
- **Teacher есептері:** жиынтық, курс прогресі, тест нәтижелері, белсенділік (heatmap), XP — сүзгілер, графиктер, кестелік балама, қауіпсіз CSV export; тек өз курстары. [docs/analytics.md](docs/analytics.md).
- **Admin:** платформа аналитикасы және read-only XP ledger тұтастығы + idempotent reconciliation.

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
110 тест (Phase 01: 63, Phase 02: 47), әрқайсысы оқшауланған SQLite базасында орындалады. Нақты браузердегі сценарийлер:
[run.mjs](tools/browser-e2e/run.mjs) (Phase 01), [phase02.mjs](tools/browser-e2e/phase02.mjs) (Phase 02). Толығырақ: [docs/testing.md](docs/testing.md).

## Қазіргі шектеулер
- Email растау, құпиясөзді email арқылы қалпына келтіру, 2FA, файл жүктеу жоқ.
- AI ұсыныстары/қателерді талдау (Phase 03) әлі іске асырылмаған; апталық мақсаттар (Phase 02-дегі міндетті емес функция) жоқ.
- XP кері алынбайды (әдейі, [xp-rules.md](docs/xp-rules.md)); Safari/Firefox-та браузерлік тест жүргізілмеген.
- SQLite — бір серверлік орнатуға арналған; каталог іздеуі кирилл әріптерінде регистрге сезімтал.
- Уақыт (мерзім) UTC бойынша көрсетіледі; streak/апта шекаралары `Gamification:TimeZoneId` бойынша.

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
| [phase-02-handoff.md](docs/phase-02-handoff.md) | Phase 02-ге өту нұсқаулығы (тарихи) |
| [xp-rules.md](docs/xp-rules.md) | XP ережелері, ledger, деңгей, backfill |
| [gamification.md](docs/gamification.md) | Геймификация архитектурасы, ER/sequence диаграммалары |
| [analytics.md](docs/analytics.md) | Есептер, метрика формулалары, CSV, графиктер |
| [phase-02-report.md](docs/phase-02-report.md) | Phase 02 қорытынды есебі |
| [phase-03-handoff.md](docs/phase-03-handoff.md) | Phase 03 (AI) кезеңіне өту нұсқаулығы |
