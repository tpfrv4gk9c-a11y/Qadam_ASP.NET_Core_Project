# XP ережелері

XP тек серверде, тек нақты оқу әрекетінен, тек бір рет беріледі. Клиенттен келетін `userId`, XP мөлшері, деңгей немесе балл ешқашан қабылданбайды.

## Марапаттар

| Ереже (`XpEvent.RuleCode`) | Қашан | XP (әдепкі) | Бір рет — неге байланысты | `OccurredAt` |
|---|---|---|---|---|
| `RESOURCE_COMPLETED` | Материалды алғаш аяқтағанда | 10 | студент + материал | `ResourceProgress.CompletedAt` |
| `TEST_FIRST_PASS` | Логикалық тесттен алғаш өткенде (attempt snapshot бойынша `Passed`) | 30 | студент + тест (attempt емес) | бірінші өткен attempt-тің `SubmittedAt` |
| `ASSIGNMENT_PASSED` | Тапсырма алғаш рет **қорытынды** баға алғанда (`Graded`, «қайта тапсыру қажет» емес) және `Score / MaxScore ≥ 60%` | 40 | студент + тапсырма (submission/revision емес) | бағалау уақыты (`GradedAt`) |
| `COURSE_COMPLETED` | Курстың барлық міндетті жарияланған материалдары аяқталғанда | 50 | студент + курс | соңғы материалды аяқтау уақыты |

Сомалар `appsettings.json → Gamification` бөлімінде бапталады (`ResourceCompletedXp`, `TestFirstPassXp`, `AssignmentPassedXp`, `AssignmentPassThresholdPercent`, `CourseCompletedXp`). Марапат сәтінде сома `XpEvent.Points`-ке **көшіріледі** — кейінгі баптау өзгерісі бұрынғы ledger-ді өзгертпейді (тест: `XpAmounts_AreCopiedIntoLedger_ConfigChangeDoesNotRewriteHistory`).

## XP берілмейтін әрекеттер
Тіркелу, кіру/шығу, курсқа тіркелу, материалды ашу немесе қайта ашу, материалды қайта аяқтау, өтпеген тест, тесттен қайта өту, тапсырманы жай жіберу, 60%-дан төмен баға, «қайта тапсыру қажет» бағасы, қайта бағалау (жоғарылату да, төмендету да), жетістік ашылуы.

## Ledger
- `XpEvents` — жалғыз шындық көзі: `TotalXp = SUM(Points)`. XP ешқайда бөлек сақталмайды.
- Жазбалар **immutable**: `ApplicationDbContext.SaveChangesAsync` `XpEvent` өзгерту/жою әрекетін тоқтатады.
- Қайталанудан қорғаныс екі деңгейде: детерминистік `EventKey = xp:{rule}:{studentId}:{sourceId}` (UNIQUE) және `UNIQUE(UserId, RuleCode, SourceId)`.
- XP оқу әрекетімен **бір транзакцияда** (SQLite `BEGIN IMMEDIATE`) жазылады: әрекет сақталып, XP жоғалып кетуі немесе керісінше болуы мүмкін емес.

## Кері алу (revocation) жоқ — әдейі
Материал/тест архивтелсе, курс мазмұны өзгерсе немесе тапсырма қайта бағаланса, бұрын берілген XP **алынбайды**. Себебі: XP — өткен оқу әрекетінің тарихи фактісі; ledger immutable; кері алу студентке түсініксіз және жарыс жағдайларын тудырады. Admin XP-ті қолмен өзгерте алмайды.

## Деңгей
Бір орталық формула (`LevelInfo.From`):
```
Level         = 1 + floor(TotalXp / XpPerLevel)     (XpPerLevel әдепкі 100)
XpIntoLevel   = TotalXp mod XpPerLevel
XpToNextLevel = Level × XpPerLevel − TotalXp
```
Деңгей сақталмайды — әр жолы ledger-ден есептеледі. `UserProfile.AcknowledgedLevel` тек «жаңа деңгей» хабарламасын бір рет көрсету үшін (шартты UPDATE).

## Backfill / reconciliation
`XpReconciliationService` (Admin → «XP ledger», немесе `Gamification:ReconcileOnStartup=true`):
- Тек сақталған жарамды деректер, бастапқы уақыт белгілері сақталады, idempotent (екінші іске қосу 0 қосады).
- XP алушы — `StudentId` (бағалаған оқытушы емес).
- Курс аяқтау тек уақыты сенімді болса: курс мазмұны (тақырып/материал құру немесе өзгерту) соңғы аяқтаудан **кейін өзгермеген**. Әйтпесе — «уақыты белгісіз» деп өткізіледі, ойдан шығарылмайды.
- `ReconcileOnStartup` тек `appsettings.Development.json`-да қосулы. **Production базасында рұқсатсыз және backup-сыз іске қоспаңыз.**
