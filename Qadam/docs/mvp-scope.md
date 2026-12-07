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

## Phase 02 — Gamification & Analytics (аяқталды)
| Блок | Күйі | Құрамы / дәлел |
|---|---|---|
| XP ledger | ✅ COMPLETE | 4 ереже (10/30/40/50, бапталады), бір рет, бір транзакцияда, immutable, екі UNIQUE — [xp-rules.md](xp-rules.md) |
| Concurrency | ✅ COMPLETE | `GamificationConcurrencyTests` (4); SQLite busy → 503 |
| Backfill / reconciliation | ✅ COMPLETE | idempotent, бастапқы уақыт, уақыты белгісіз курс аяқтауы ойдан шығарылмайды |
| Деңгей | ✅ COMPLETE | `1 + floor(XP/100)`, level-up хабарламасы бір рет |
| 17 жетістік | ✅ COMPLETE | каталог sync, нақты метрикалар, хабарламалар бір рет |
| Streak | ✅ COMPLETE | `TimeProvider` + `TimeZoneId` |
| Рейтинг | ✅ COMPLETE | барлық уақыт / апта / курс, opt-in, email жоқ |
| Курс аяқталуы | ✅ COMPLETE | `CourseCompletions`, тек міндетті жарияланған материалдар |
| Student беттері | ✅ COMPLETE | dashboard, жетістіктер, XP тарихы, рейтинг, профиль |
| Teacher есептері | ✅ COMPLETE | 5 есеп, сүзгілер, графиктер + кестелік балама, CSV, оқшаулау — [analytics.md](analytics.md) |
| Admin | ✅ COMPLETE | аналитика + read-only ledger тұтастығы |
| Тесттер / E2E | ✅ COMPLETE | 110/110; Phase 02 E2E 38/38 |
| Апталық мақсаттар (міндетті емес) | ⛔ NOT DONE | әдейі қалдырылды — [phase-03-handoff.md](phase-03-handoff.md) |

Phase 02-ге кірмейді: XP кері алу (әдейі жоқ), Admin-нің XP-ті қолмен өзгертуі, жетістіктерді UI арқылы өңдеу, email/push хабарламалар.
Толық есеп: [phase-02-report.md](phase-02-report.md).

## Phase 03 — AI & Personalized Learning (іске асты; live Groq UNVERIFIED)
| Функция | Күйі |
|---|---|
| Тест қателерін AI арқылы талдау (міндетті) | ✅ COMPLETE (fake/mock provider-мен тексерілді) |
| AI материал ұсынысы + «Жүйелік ұсыным» fallback (міндетті) | ✅ COMPLETE (fake/mock provider-мен тексерілді) |
| AI Tutor (міндетті емес) | ✅ COMPLETE (fake/mock provider-мен тексерілді) |
| 7 күндік оқу жоспары (міндетті емес) | ✅ COMPLETE (fake/mock provider-мен тексерілді) |
| Dashboard AI блогы, Teacher «Оқу қиындықтары», Admin AI мониторинг | ✅ COMPLETE |
| Квота/лимит/журнал, келісім, қауіпсіздік | ✅ COMPLETE |
| Нақты Groq API-мен тексеріс | ⚠️ UNVERIFIED — кілт жоқ; `dotnet run -- --ai-smoke` дайын |

**Phase 03-ке кірмеді:** streaming жауап, толық UI/UX redesign ([phase-04-handoff.md](phase-04-handoff.md)), Groq-тан басқа provider, санат басқару UI.
Толық есеп: [phase-03-report.md](phase-03-report.md).
