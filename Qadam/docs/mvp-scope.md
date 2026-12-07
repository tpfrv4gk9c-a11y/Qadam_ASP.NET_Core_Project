# MVP аясы (Phase 01 / 02 / 03)

## Phase 01 — Foundation & Core LMS (осы кезең, аяқталды)
| Блок | Құрамы |
|---|---|
| Identity & Profile | Тіркелу (тек Student), кіру/шығу (POST), lockout, rate limit, қауіпсіз ReturnUrl, рөлдер, профиль және құпиясөзді өзгерту, Admin Teacher құрады, бұғаттау/ашу + сессияны жою |
| Курстар | Teacher: құру (draft), өңдеу, жариялау (контент тексерісімен), draft-қа қайтару, архив; Admin: модерация. Каталог: іздеу, санат/деңгей сүзгісі, сұрыптау (жаңа/танымал/атау/ескі), беттеу. Курс беті, enrollment (қайталанбайды) |
| Тақырыптар мен материалдар | CRUD, ретін ауыстыру, жариялау/архив; материал түрлері: мәтін, код мысалы, сыртқы видео, құжат сілтемесі, сыртқы сілтеме; сабақ көру (алдыңғы/келесі), аяқтау, прогресс |
| Тесттер | CRUD, single-choice және true/false, өту пайызы, уақыт шегі, жариялау/архив, серверлік бағалау, тарих, қайталанған submit қорғанысы, snapshot |
| Тапсырмалар | CRUD, жариялау/архив, мәтін/код/repository URL жауаптары, мерзім, тарих (revision), бағалау, пікір, қайта тапсыру, `Score ≤ MaxScore`; код орындалмайды |
| Dashboard-тар | Student / Teacher / Admin — тек нақты DB сұраныстарынан |
| Инфрақұрылым | SQLite + migration-дар, Identity bootstrap, Development seed (6 курс), security headers, қазақша қате беттері, тесттер, құжаттама |

## Phase 01 Acceptance Criteria
| # | Критерий | Күйі | Дәлел |
|---|---|---|---|
| 1 | .NET 10 Release build | ✅ COMPLETE | `dotnet build Qadam.slnx -c Release` — 0 warning, 0 error |
| 2 | Нақты SQLite DB және migration-дар | ✅ COMPLETE | 2 migration, `has-pending-model-changes` таза, dev DB-ға қолданылды |
| 3 | Identity жұмыс істейді | ✅ COMPLETE | `AuthenticationIntegrationTests`, `SecurityIntegrationTests` |
| 4 | Student / Teacher / Admin рөлдері | ✅ COMPLETE | `Roles.cs`, `IdentityBootstrapper`, area `[Authorize]` |
| 5 | Registration / Login / Logout | ✅ COMPLETE | HTTP тесттер + браузер E2E (1–4, 14, 27 қадамдар) |
| 6 | Профиль | ✅ COMPLETE | `Profile_UpdateAndPasswordChange_Work_AndOldPasswordStopsWorking` |
| 7 | Teacher курс және материал басқарады | ✅ COMPLETE | `ManagementIntegrationTests`, E2E 5–8 |
| 8 | Teacher тест пен тапсырма құрады | ✅ COMPLETE | E2E 9–12, `EndToEndFlowTests` |
| 9 | Student курсқа тіркеледі | ✅ COMPLETE | `DuplicateEnrollment_IsIdempotent...`, E2E 16 |
| 10 | Student сабақ оқып, аяқтайды | ✅ COMPLETE | E2E 17–18, `ProgressServiceTests` |
| 11 | Прогресс серверде есептеледі | ✅ COMPLETE | `ProgressService.GetCourseProgressAsync`, `CourseProgress_IsCalculated...` |
| 12 | Student тест тапсырады | ✅ COMPLETE | E2E 19–20, `TestIntegrityTests` |
| 13 | Тест балы серверде есептеледі | ✅ COMPLETE | `TestService.SubmitAsync` (snapshot), `Score_IsCalculatedOnServer...` |
| 14 | Student тапсырма тапсырады | ✅ COMPLETE | E2E 21, `LearningAndAssignmentTests` |
| 15 | Teacher тапсырманы бағалайды | ✅ COMPLETE | E2E 22, `Regrade_...`, `InvalidGrade_IsRejected` |
| 16 | Үш рөлдің dashboard-ы нақты деректермен | ✅ COMPLETE | E2E скриншоттар 01, 13, 14; `EndToEndFlowTests` dashboard тексерісі |
| 17 | Қауіпсіздік механизмдері тексерілген | ✅ COMPLETE | 15 security тест + security headers smoke + XSS браузерде |
| 18 | Автоматтандырылған тесттер өтеді | ✅ COMPLETE | 63/63 (Debug және Release) |
| 19 | Seed қайталанбайды | ✅ COMPLETE | `DevelopmentSeed_HasExpectedVolume_AndIsIdempotent`; оқшауланған E2E базасы 3 рет қайта іске қосылды — seed курстары 6/18/60 күйінде қалды |
| 20 | Жалған функционал нақты ретінде көрсетілмейді | ✅ COMPLETE | Басты беттегі жалған статистика алынды; Games/Assistant — адал placeholder; `site.js`-те жалған AI/XP жоқ |
| 21 | README және құжаттама | ✅ COMPLETE | `README.md`, `docs/*.md` |
| 22 | Phase 02 handoff | ✅ COMPLETE | [phase-02-handoff.md](phase-02-handoff.md) |

## Phase 01-ге кірмейді (әдейі)
- Email растау, құпиясөзді email арқылы қалпына келтіру, 2FA.
- Файл жүктеу (тапсырмаға файл тіркеу, курс мұқабасын жүктеу — тек URL).
- Сертификаттар, төлем, форум/чат, хабарландырулар.
- Multiple-choice (бірнеше дұрыс жауап), ашық жауапты және код тапсыратын (auto-graded) тест сұрақтары.

## Phase 02 — Gamification & Analytics (келесі)
- XP ережелері (`XpEvent`, `EventKey` арқылы idempotent), level, achievements (`Achievement`/`UserAchievement` — анықтамалық seed-те бар), streak, leaderboard.
- Аналитика: `AnalyticsEvent` оқиғаларынан курс/студент/тест бойынша есептер.
- Қазіргі `/Home/Games` беті — Phase 02 placeholder (жалған XP жоқ).
- Толық нұсқаулық: [phase-02-handoff.md](phase-02-handoff.md).

## Phase 03 — AI
- Материал ұсыну (`Recommendation`), тест қателерін талдау (`AiAnalysis`), AI көмекші.
- Қазіргі `/Home/Assistant` беті — Phase 03 placeholder (жалған чат жоқ). AI provider кілттері тек secret store арқылы берілуі тиіс.
