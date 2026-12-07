# Qadam — Implementation Status

> Жұмыс журналы және талаптар бойынша нақты күй. Сессия үзілсе, келесі агент осы файлдан жалғастырады.
> Статустар: **COMPLETE** · **PARTIAL** · **MISSING** · **MOCK** · **BROKEN** · **UNVERIFIED**

## Журнал (соңғы жаңарту: 2026-12-07)
| Өріс | Мәні |
|---|---|
| Қазіргі жұмыс | Phase 01 аяқталды. Келесі: Phase 02 (Gamification & Analytics) — [phase-02-handoff.md](phase-02-handoff.md) |
| Соңғы build | `dotnet build Qadam.slnx -c Release` → 0 warning, 0 error (Debug та таза) |
| Соңғы тест | `dotnet test Qadam.slnx -c Release` → **63 passed, 0 failed, 0 skipped** |
| Браузер E2E | `tools/browser-e2e/run.mjs` → 27/27 қадам, JS/console қатесі және 5xx жоқ |
| Migration | `InitialCreate`, `Phase01Hardening`; `has-pending-model-changes` → өзгеріс жоқ; dev DB-ға қолданылды |
| Тәуелділік аудиті | `dotnet list package --vulnerable --include-transitive` → осал пакет жоқ |
| `git diff --check` | Таза (tracked файлдар); жаңа файлдарда trailing whitespace жоқ |
| Кедергілер | Жоқ. Commit/push жасалмаған (пайдаланушы талабы бойынша) |
| Келесі нақты әрекет | Пайдаланушы өзгерістерді қарап, commit жасайды; содан кейін Phase 02 |

### Аяқталған блоктар (хронология)
1. Бастапқы тексеру: Git root `Qadam_ASP.NET_Core_Project/`, бір commit `41ea0f6`; Codex өзгерістері uncommitted; dev DB 6/18/36/12/60/6, 1 migration.
2. Schema hardening: `TestAttempt` snapshot бағандары + `Phase01Hardening` migration (backfill).
3. Сервистер: транзакциялық аналитика (`StageAsync`), `EnrollmentService`, test snapshot + atomic submit, тапсырма revision/бағалау ережелері, publication status тексерістері.
4. Teacher CRUD толықтырылды (topic/resource edit + reorder + archive, test edit/archive + сұрақ edit/delete/reorder, assignment edit/publish/archive), Admin курс модерациясы, сессияны жою.
5. Identity bootstrap пен Development seed бөлінді; seed мағыналы қазақша контентпен ауыстырылды (idempotent, legacy шаблонды жаңарту).
6. Infrastructure: security headers, бизнес-қате фильтрі, қазақша Identity қателері, status беттері, runtime options, Unicode HTML encoder.
7. Front-end: жалған статистика/AI/XP алынды, қайталанған навигация түзетілді, dark/mobile, favicon.
8. Тесттер: +47 (барлығы 63), бастапқы 16 өзгертілмеген.
9. Нақты dev DB-да migration + seed + үш рөлмен smoke; оқшауланған DB-да браузер E2E, 18 скриншот.
10. Release build, аудит, құжаттама.

### Өзгертілген / жаңа файлдар (қысқаша)
- Өзгертілген (tracked): `Program.cs`, `Qadam.csproj`, `README.md`, `Controllers/HomeController.cs`, `Views/Home/{Index,Games,Assistant}.cshtml`, `Views/Shared/_Layout.cshtml`, `Views/_ViewImports.cshtml`, `wwwroot/js/site.js`.
- Жойылған (tracked): `Views/Home/{Courses,Login,Register}.cshtml` — нақты `Views/Courses`, `Views/Account` беттерімен ауыстырылды; ескі URL-дер 301 redirect.
- Жаңа: `Areas/**`, `Controllers/{Account,Courses,Profile}Controller.cs`, `Data/**`, `Infrastructure/**`, `Migrations/**`, `Models/**`, `Options/**`, `Services/**`, `ViewModels/**`, `Views/{Account,Courses,Profile}/**`, `Views/Shared/{_AuthLayout,_DashboardLayout,_LessonContent}.cshtml`, `Tests/**`, `docs/**`, `tools/browser-e2e/**`, `wwwroot/css/app.css`, `wwwroot/favicon.svg`, `appsettings*.json`, `global.json`, `.config/dotnet-tools.json`, `.gitignore`, `Qadam.slnx`.

## Университет тапсырмасы: "23. AI және ойындандыруы бар әмбебап білім беру платформасы"

### Міндетті модульдер
| Модуль | Статус | Дәлел (код / тест) |
|---|---|---|
| Профильдер | COMPLETE | `Controllers/ProfileController.cs`, `Views/Profile/*`; тест `Profile_UpdateAndPasswordChange_Work_AndOldPasswordStopsWorking` |
| Рөлдер | COMPLETE | `Data/Identity/Roles.cs`, `IdentityBootstrapper`, area `[Authorize(Roles=...)]`; тесттер `PublicRegistration_IgnoresRoleFields...`, `AdminArea_IsRestricted...` |
| Курстар | COMPLETE | `Areas/Teacher/Controllers/CoursesController.cs`, `Controllers/CoursesController.cs`, `Areas/Admin/Controllers/CoursesController.cs`; `Catalog_FiltersSortsAndClampsPagination`, E2E |
| Материалдар | COMPLETE | `Areas/Teacher/Controllers/ContentController.cs`, `Areas/Student/Controllers/LearningController.cs`, `LessonContentParser`; `Teacher_ReordersTopicsAndResources...`, `ResourceInDraftTopic...` |
| Тесттер | COMPLETE | `Services/Implementations/TestService.cs`, `Areas/Teacher/Controllers/TestsController.cs`, `Areas/Student/Controllers/TestsController.cs`; `TestIntegrityTests` (8), `TestServiceTests` (4) |
| Тапсырмалар | COMPLETE | `Services/Implementations/AssignmentService.cs`, Teacher/Student `AssignmentsController`; `LearningAndAssignmentTests`, `AssignmentEdit_CannotLowerMaxScoreBelowGivenGrade` |
| AI | MISSING (Phase 03) | Тек схема (`Recommendation`, `AiAnalysis`) және адал placeholder `Views/Home/Assistant.cshtml`; жалған чат жоқ (MOCK емес) |
| XP және жетістіктер | MISSING (Phase 02) | Тек схема (`XpEvent`, `Achievement`, `UserAchievement`) + жетістік анықтамалығы seed-те; `Views/Home/Games.cshtml` — адал placeholder |
| Талдау (analytics) | PARTIAL | `AnalyticsEvent` нақты әрекеттерден атомарлы жазылады (`AnalyticsService`); есеп беттері — Phase 02 |

### Міндетті AI функциялары
| Функция | Статус | Ескерту |
|---|---|---|
| Оқу материалдарын жеке ұсыну | MISSING (Phase 03) | `Recommendation` кестесі дайын |
| Тест қателерін талдау | MISSING (Phase 03) | `AiAnalysis` кестесі + `AttemptAnswer` snapshot-тары (сұрақ мәтіні, таңдалған/дұрыс жауап) талдауға дайын |

### Ойындандыру талабы (сервер жағында, нақты әрекеттермен байланысты)
| Талап | Статус | Ескерту |
|---|---|---|
| XP нақты оқу әрекеттерінен, серверде | MISSING (Phase 02) | Негізі дайын: idempotent `AnalyticsEvent` (кілттер, транзакция шекаралары) |
| Клиенттегі жалған XP жоқ | COMPLETE | `wwwroot/js/site.js` — тек UI көмекшілері; басты беттегі "+24 ұпай" алынды |

### Міндетті есептер
| Есеп | Статус | Дәлел |
|---|---|---|
| 1. Курс прогресі | COMPLETE | `ProgressService.GetCourseProgressAsync/GetCoursesProgressAsync`; Student dashboard, Teacher `Courses/Students` |
| 2. Тест нәтижелері | COMPLETE | Student `Tests/History`, `Tests/Result`; Teacher dashboard орташа балл |
| 3. Студент белсенділігі | PARTIAL | Оқиғалар `AnalyticsEvents`-те жиналады; арнайы есеп беті — Phase 02 |
| 4. XP және жетістіктер | MISSING (Phase 02) | — |
| 5. Оқытушының жиынтық есебі | PARTIAL | Teacher dashboard (курстар, студенттер, тексерілмеген жұмыстар, орташа балл) + Students беті; толық есеп — Phase 02 |

### Қорғау сценарийі
| Қадам | Статус |
|---|---|
| Курс құру | COMPLETE (E2E 5–13) |
| Студент тіркеледі | COMPLETE (E2E 14–16) |
| Материалды ашады | COMPLETE (E2E 17–18) |
| Тест тапсырады | COMPLETE (E2E 19–20) |
| AI қателерді талдайды | MISSING (Phase 03) |
| XP беріледі | MISSING (Phase 02) |
| Оқытушы dashboard көреді | COMPLETE (E2E 24, скриншот 14) |

## Phase 01 функциялары (егжей-тегжейлі)
| Функция | Статус | Дәлел |
|---|---|---|
| Тіркелу (тек Student), бірегей email | COMPLETE | `AccountController.Register`; `PublicRegistration_CreatesStudentOnly...` |
| Кіру / POST logout / CSRF | COMPLETE | `AuthenticatedPostWithoutAntiforgeryToken_IsRejected`, `UnsafePostWithoutAntiforgery_IsRejected` |
| Lockout, біртұтас қате | COMPLETE | `RepeatedFailedLogins_LockTheAccount`, `InvalidLogin_ShowsGenericError...` |
| Қауіпсіз ReturnUrl | COMPLETE | `Login_DoesNotFollowExternalReturnUrl` (3 нұсқа), `Login_FollowsLocalReturnUrl` |
| Login/Register rate limit | COMPLETE | `Program.cs` `AddRateLimiter("auth")`; `LoginPosts_AboveLimit_Return429_WhileGetPagesStayAvailable` |
| Профиль, құпиясөз ауыстыру | COMPLETE | `ManagementIntegrationTests` |
| Admin Teacher құрады | COMPLETE | `AdminArea_IsRestricted_AndAdminCanCreateTeacher`, E2E 2 |
| Бұғаттау/ашу + сессияны жою | COMPLETE | `BlockedUser_ActiveSessionIsInvalidated...`, `Admin_ArchivesCourse..._AndUnlocksUser` |
| Курс: құру/өңдеу/жариялау/draft/архив, ownership | COMPLETE | `Teacher_CannotManageAnotherTeachersCourse`, E2E |
| Каталог: іздеу/сүзгі/сұрыптау/беттеу | COMPLETE | `Catalog_FiltersSortsAndClampsPagination`, E2E 15 |
| Enrollment (қайталанбайды) | COMPLETE | `DuplicateEnrollment_IsIdempotent...`, `DuplicateEnrollment_IsRejected` |
| Тақырып/материал CRUD, reorder, archive | COMPLETE | `Teacher_ReordersTopicsAndResources...` |
| Сабақ көру (алдыңғы/келесі), аяқтау, прогресс | COMPLETE | E2E 17–18, `ProgressServiceTests` |
| Тест: CRUD, single-choice + true/false, өту %, уақыт шегі, жариялау/архив | COMPLETE | `Teacher_EditsAndDeletesQuestionsInDraft...`, E2E 9–11 |
| Тест: серверлік бағалау, тарих, қайталанған submit, snapshot | COMPLETE | `TestIntegrityTests`, `TestServiceTests` |
| Тест таймері (UI) | COMPLETE | `site.js` тек көрсетеді; мерзім серверде (`ExpiredAttempt_IsRejected`) |
| Тапсырма: CRUD, мерзім, мәтін/код/URL, тарих, бағалау, пікір, қайта тапсыру, `Score ≤ MaxScore`, код орындалмайды | COMPLETE | `LearningAndAssignmentTests`, `AssignmentServiceTests`, E2E 21–23 (XSS мәтін ретінде) |
| Dashboard-тар (3 рөл, нақты деректер) | COMPLETE | `EndToEndFlowTests`, скриншоттар 01, 13, 14 |
| Seed 6/18/36/12/60/6, idempotent, мағыналы | COMPLETE | `SeedAndBootstrapTests` (3), нақты dev DB |
| Security headers, қазақша қате беттері, HTTP 500 жоқ | COMPLETE | `SecurityHeaders_ArePresent...`, `ExpectedBusinessErrors_DoNotBecomeHttp500` |
| Desktop/mobile, light/dark | COMPLETE (Chrome) / UNVERIFIED (Safari, Firefox, нақты құрылғылар) | Браузер E2E, скриншоттар 15–18 |
| Қолжетімділік (screen reader) | UNVERIFIED | `aria-*` атрибуттары бар, бірақ құралмен тексерілмеген |

**BROKEN:** жоқ. **MOCK:** жоқ (бұрынғы жалған статистика, AI чат және XP алынды).
