# Phase 04 handoff — UI/UX redesign алдындағы толық интерфейс тізімі

> Phase 03 толық redesign жасамады (талап бойынша). Бұл құжат — келесі кезеңге арналған **инвентарь және ескертпелер**.
> Redesign кезінде функционал, маршруттар, форма өрістерінің атаулары (`name`), `data-*` атрибуттары және серверлік тексерістер сақталуы керек:
> E2E скрипттері (`tools/browser-e2e/*.mjs`) мен integration тесттері солар арқылы жұмыс істейді.

## 1. Layout-тар және ортақ компоненттер
| Файл | Қолданылуы | Ескертпе |
|---|---|---|
| `Views/Shared/_Layout.cshtml` | Жария беттер (басты, каталог, курс, ойындар, AI сипаттамасы) | Theme toggle, mobile мәзір (`site.js`) |
| `Views/Shared/_AuthLayout.cshtml` | Кіру, тіркелу, AccessDenied | `button.auth-submit` — E2E селекторы |
| `Views/Shared/_DashboardLayout.cshtml` | Student/Teacher/Admin areas | Sidebar рөлге қарай; `ai.js`, `charts.js` жүктеледі; `aria-current="page"` |
| `Views/Shared/_Icon.cshtml` | Inline SVG иконкалар (`model` = атау) | Phase 03 қосқандары: sparkle, chat, plan, copy, trash, edit, plus |
| `Views/Shared/_LessonContent.cshtml` | Сабақ мазмұны (LessonContentParser) | Код блоктары |
| `Views/Shared/_AiText.cshtml`, `_AiInline.cshtml` | AI мәтінін қауіпсіз көрсету | HTML құрмау қағидасын сақтаңыз; `data-copy-code` |
| `Views/Shared/_LevelCard.cshtml` | Деңгей картасы | `.level-card b.big` — E2E селекторы |
| `Views/Shared/Components/GamificationToasts/Default.cshtml` | XP/жетістік хабарламалары | `[data-toast]` |

## 2. Беттер (75 view)
### Жария / аккаунт
`Home/Index`, `Home/Games`, `Home/Assistant` (Phase 03: AI сипаттамасы), `Home/{Error,BusinessError,NotFoundPage,Status}`, `Courses/{Index,Details}`, `Account/{Login,Register,AccessDenied}`, `Profile/{Index,ChangePassword}`.

### Student (`/Student/...`)
| Бет | Маршрут | Phase 03 өзгерісі |
|---|---|---|
| Dashboard | `/Student` | «AI көмекші» блогы (AI/жүйелік ұсыныс, әлсіз тақырып, соңғы талдау, жоспар, Tutor) |
| Курс / сабақ | `/Student/Learning/{Course,Resource}/{id}` | — |
| Тест: тапсыру, нәтиже, тарих | `/Student/Tests/{Take,Result,History}` | Нәтижеде `.ai-cta` панелі |
| Тапсырмалар | `/Student/Assignments/{Index,Details}` | — |
| Жетістіктер, XP тарихы, рейтинг | `/Student/Gamification/*` | — |
| **AI көмекші (hub)** | `/Student/Ai` | Жаңа: келісім, лимиттер |
| **AI талдау** | `/Student/Ai/Analysis/{attemptId}` | Жаңа |
| **AI ұсыныстар** | `/Student/Ai/Recommendations` | Жаңа: `_RecommendationCard`, `_SystemRecommendations` |
| **Оқу жоспары** | `/Student/Ai/StudyPlan?courseId=` | Жаңа |
| **AI Tutor** | `/Student/Tutor`, `/Student/Tutor/Index/{id}` | Жаңа: сұхбат тізімі, чат, composer |

### Teacher (`/Teacher/...`)
Dashboard (Phase 03: «Оқу қиындықтары»), Courses `{Index,Create,Edit,Students}`, Content `{Manage,EditTopic,EditResource}`, Tests `{Index,Manage,Edit,EditQuestion}`, Assignments `{Index,Edit,Submissions}`, Reports `{Index,Progress,Tests,Activity,Xp}` + partials.

### Admin (`/Admin/...`)
Dashboard, Users `{Index,CreateTeacher}`, Courses, Gamification (ledger тұтастығы), **Ai (жаңа: AI мониторинг)**.

## 3. Стильдер мен скрипттер
| Файл | Көлемі | Мазмұны |
|---|---|---|
| `wwwroot/css/style.css` | ~12.7 KB | Жария беттер, токендер (`--purple`, `--navy`, `--line`, `--surface`, `--bg`, `--text`, `--muted`), `.btn*` |
| `wwwroot/css/app.css` | ~23 KB | Dashboard, формалар, кестелер, Phase 01/02/03 блоктары (минификацияланған және кейін қосылған бөлімдер аралас) |
| `wwwroot/js/site.js` | Theme, mobile мәзір, таймер, toast | |
| `wwwroot/js/charts.js` + `lib/chartjs` | Teacher есептері | |
| `wwwroot/js/ai.js` | AI формалары: loading, double-submit, fetch+AbortController (Тоқтату), Ctrl+Enter, ұсынылған сұрақ, clipboard, confirm, чат scroll | CSP `script-src 'self'` — inline script қоспаңыз |

Phase 03 CSS кластары (`app.css` соңында): `ai-label, ai-generated, ai-card, ai-cta, ai-consent, ai-off, ai-content, inline-code, spinner, code-wrap, code-lang, copy-btn, link-btn, resource-links, weak-topic, teacher-note, mistake-card, rec-grid, rec-card, rec-meta, system-recs, plan-grid, plan-day, checklist, minutes, tutor-shell, tutor-sidebar, tutor-list, tutor-main, tutor-head, chat-log, chat-empty, msg, bubble, msg-state, suggestions, chip, composer, status-badge.ok/.alt/.danger, visually-hidden` — light/dark және 850/650px breakpoint-тері бар.

## 4. Redesign-да шешуге тұрарлық UX мәселелері (бақыланған)
1. `app.css` — бір жолға минификацияланған Phase 01 бөлігі + кейінгі қосымшалар; дизайн-токендер жүйесіне және компонент файлдарына бөлу керек.
2. Mobile-да dashboard sidebar көлденең мәзірге айналады, бірақ көп пункт (Student-те 11) — бөлек «More»/төменгі навигация қажет.
3. AI талдау беті ұзын (әр қатеге 4 бөлім) — collapse/accordion немесе қате бойынша навигация.
4. Tutor: streaming жоқ (тек spinner + «Тоқтату»); мобильде сұхбат тізімі чаттың үстінде тұр — drawer керек.
5. Бос күйлер мен қате күйлері әр бетте әртүрлі стильде (`empty-state`, `notice`, `muted`) — бірыңғай компонент.
6. Кестелер мобильде көлденең scroll; карточкалық көрініс қарастыру.
7. Санаттарды (CourseCategories) басқаратын UI жоқ — тек Development seed (Phase 03 E2E Testing ортасында санатты қолмен қосуға мәжбүр болды). Admin-ге санат CRUD қосу ұсынылады.
8. Қолжетімділік: `aria-*` бар, бірақ screen reader-мен тексерілмеген (UNVERIFIED); фокус күйлері мен контраст аудиті қажет.
9. Safari/Firefox және нақты мобильді құрылғыларда тексерілмеген.

## 5. Сақталуы тиіс инварианттар
- AI мазмұны әрқашан «AI жасаған · қателесуі мүмкін» белгісімен; жүйелік ұсыныс «AI емес» деп белгіленеді.
- AI мәтіні ешқашан `@Html.Raw` арқылы шығарылмайды.
- Dashboard ашылғанда AI шақырылмайды.
- Барлық POST — anti-forgery token-мен; `data-ai-form`, `data-ai-stoppable`, `data-ai-stop`, `data-suggest`, `data-copy-code`, `data-copy-answer`, `data-confirm` атрибуттары `ai.js`-пен байланысты.
- Скриншоттар: `docs/screenshots/` (Phase 01 — 18, phase-02 — 22, phase-03 — 17) — redesign-нан кейін салыстыру үшін.
