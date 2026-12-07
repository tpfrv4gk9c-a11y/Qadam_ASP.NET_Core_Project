# Орнату және конфигурация

## Талаптар
- .NET SDK **10.0.401** (`global.json` бекітеді; `rollForward: latestPatch`)
- Қосымша құрал: `dotnet-ef 10.0.15` (`.config/dotnet-tools.json`, `dotnet tool restore` арқылы)
- Браузердегі E2E үшін (міндетті емес): Node.js 20+ және жүйеде орнатылған Google Chrome

## Development режимінде іске қосу
```bash
cd Qadam
dotnet tool restore
dotnet restore
dotnet user-secrets init                     # бір рет
dotnet user-secrets set "Bootstrap:AdminEmail"    "admin@qadam.local"
dotnet user-secrets set "Bootstrap:AdminPassword" "<кемінде 8 таңба, бас/кіші әріп, сан>"
dotnet user-secrets set "Seed:TeacherPassword"    "<күшті құпиясөз>"
dotnet user-secrets set "Seed:StudentPassword"    "<міндетті емес: demo студент үшін>"
dotnet run
```
Development-те іске қосылғанда:
1. `Database:ApplyMigrationsOnStartup=true` — migration-дар автоматты қолданылады.
2. `IdentityBootstrapper` рөлдерді (Student/Teacher/Admin) және конфигурацияда берілсе Admin аккаунтын құрады.
3. `DevelopmentSeeder` (`Seed:Enabled=true`) санаттарды, demo оқытушыны және 6 курсты жүктейді. `Seed:StudentPassword` берілсе ғана demo студент құрылады.
4. `AchievementCatalog.SyncAsync` 17 жетістікті idempotent синхрондайды (барлық ортада).
5. `Gamification:ReconcileOnStartup=true` болса (тек `appsettings.Development.json`-да) — XP backfill/reconciliation ([xp-rules.md](xp-rules.md#backfill--reconciliation)).

Құпиясөз берілмесе, аккаунт құпиясөзсіз құрылады және оған кіру мүмкін емес — бұл әдейі: source code-та ешқандай құпиясөз жоқ.
Environment variables арқылы да беруге болады: `Bootstrap__AdminEmail`, `Bootstrap__AdminPassword`, `Seed__TeacherPassword` т.б.

## Конфигурация бөлімдері
| Кілт | Әдепкі | Сипаттама |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `Data Source=Data/qadam.db` | SQLite файлы (ContentRoot-қа қатысты) |
| `Database:ApplyMigrationsOnStartup` | `false` (Dev: `true`) | Іске қосылғанда `Migrate()` шақыру |
| `Database:RunStartupTasks` | `true` | Bootstrap/seed орындау (тесттерде `false`) |
| `Bootstrap:AdminEmail` / `AdminPassword` / `AdminFullName` | бос | Бірінші Admin; барлық ортада жұмыс істейді |
| `Seed:Enabled` | `false` (Dev: `true`) | Demo контент (тек Development) |
| `Seed:TeacherEmail` / `TeacherPassword` | `teacher@qadam.local` / жоқ | Demo оқытушы |
| `Seed:StudentEmail` / `StudentPassword` | `student@qadam.local` / жоқ | Demo студент (құпиясөз берілсе ғана) |
| `Security:SessionMinutes` | 60 | Auth cookie мерзімі (sliding) |
| `Security:MaxFailedAccessAttempts` / `LockoutMinutes` | 5 / 15 | Lockout |
| `Security:SecurityStampValidationSeconds` | 60 | Бұғатталған/құпиясөзі өзгерген пайдаланушының сессиясы осы уақыт ішінде жойылады |
| `Security:AuthRateLimitPermits` / `AuthRateLimitWindowMinutes` | 10 / 5 (Dev: 50) | Login/Register POST үшін IP бойынша шектеу |

| `Gamification:ResourceCompletedXp` / `TestFirstPassXp` / `AssignmentPassedXp` / `CourseCompletedXp` | 10 / 30 / 40 / 50 | XP сомалары (марапат сәтінде ledger-ге көшіріледі) |
| `Gamification:AssignmentPassThresholdPercent` | 60 | Тапсырма XP-і үшін ең төменгі балл % |
| `Gamification:XpPerLevel` | 100 | `Level = 1 + floor(XP / XpPerLevel)` |
| `Gamification:TimeZoneId` | `Asia/Almaty` (код әдепкісі `UTC`) | Streak/апта шекаралары; IANA немесе Windows id; жарамсыз болса қосымша іске қосылмайды |
| `Gamification:LeaderboardPageSize` | 20 | Рейтинг жолдары |
| `Gamification:ReconcileOnStartup` | `false` (Dev: `true`) | Іске қосылғанда XP reconciliation |

| `Ai:*` | `Enabled=false` (Dev: `true`), `Model=openai/gpt-oss-120b` | AI функциялары; кілт тек `dotnet user-secrets set "Ai:ApiKey" ...` немесе `Ai__ApiKey`. Толық кесте: [ai-setup.md](ai-setup.md) |

Барлық `Security` және `Gamification` мәндері `[Range]`/`[Required]` арқылы валидацияланады (`ValidateOnStart`).

## Production бойынша ескертпелер
- `ASPNETCORE_ENVIRONMENT=Production`: HSTS қосулы, auth cookie `Secure=Always`, demo seed **орындалмайды**.
- Migration-ды deploy кезінде бөлек қолданған дұрыс: `dotnet ef database update` немесе `dotnet ef migrations bundle`. Қажет болса `Database__ApplyMigrationsOnStartup=true`.
- Migration қолданылмаған болса, startup bootstrap-ты өткізіп жібереді және лог жазады (қате схемаға жазбау үшін).
- `Phase02GamificationAnalytics` migration-ы `XpEvents` кестесін қайта құрады (SQLite шектеуі) — **алдымен базаның (WAL/SHM-мен) backup-ын жасаңыз**, қосымшаны тоқтатып қолданыңыз.
- Production-да `Gamification:ReconcileOnStartup` өшірулі қалсын; backfill-ді рұқсатпен және backup-тан кейін Admin → «XP ledger» бетінен (алдымен preview) орындаңыз.
- Admin құпиясөзін тек secret store / environment variable арқылы беріңіз. Бірінші кіруден кейін оны профильде өзгертіңіз.
- SQLite бір серверлік орнатуға жарайды. Бірнеше инстанс қажет болса, SQL Server/PostgreSQL провайдеріне көшу керек (`decimal` агрегациясы сол кезде SQL-ге қайта көшіріледі).
- Phase 03: `Ai:Enabled=true` болса Production-да `Ai:ApiKey` міндетті (әйтпесе қосымша іске қосылмайды). `Phase03ArtificialIntelligence` migration-ы да кестені қайта құрады — алдымен backup.
- DataProtection кілттері әдепкі бойынша пайдаланушы профилінде сақталады; бірнеше сервер/контейнер үшін ортақ кілт қоймасын баптаңыз.

## Тексеру командалары
```bash
dotnet build Qadam.slnx -c Release
dotnet test  Qadam.slnx -c Release
dotnet list Qadam.slnx package --vulnerable --include-transitive
dotnet ef migrations has-pending-model-changes
dotnet run -- --ai-smoke        # нақты AI provider тексерісі (кілт қажет)
```
