# Қауіпсіздік

## Аутентификация (ASP.NET Core Identity)
- Құпиясөз саясаты: кемінде 8 таңба, сан + бас әріп + кіші әріп. Email бірегей (`RequireUniqueEmail` + `NormalizedEmail` UNIQUE индексі).
- **Lockout:** 5 сәтсіз әрекеттен кейін 15 минут (`Security:*` арқылы бапталады). Жаңа аккаунттарға да қолданылады.
- **Біртұтас қате хабары:** "Email немесе құпиясөз қате." — email-дің бар-жоғы ашылмайды. Бұғатталған (`IsActive=false`) аккаунтқа да дәл осы хабар.
- **Rate limiting:** Login/Register POST — IP бойынша fixed window (әдепкі 10 сұраныс / 5 минут), асып кетсе HTTP 429 (тест: `LoginPosts_AboveLimit_Return429_WhileGetPagesStayAvailable`).
- **Logout тек POST** + antiforgery токені.
- **ReturnUrl:** тек `Url.IsLocalUrl` тексерісінен өткенде `LocalRedirect`; `//evil`, `/\evil`, `https://evil` сияқты мәндер елемейді (тест: `Login_DoesNotFollowExternalReturnUrl`).
- **Cookie:** `Qadam.Auth` — HttpOnly, SameSite=Lax, Development/Testing-тен тыс `Secure=Always`, sliding expiration 60 мин.
- **Сессияны жою:** Admin пайдаланушыны бұғаттағанда `IsActive=false`, `LockoutEnd=max` және `UpdateSecurityStampAsync` орындалады. `SecurityStampValidator` (60 с) белсенді cookie-ді жарамсыз етеді. Құпиясөз/профиль өзгергенде `RefreshSignInAsync`. Тест: `BlockedUser_ActiveSessionIsInvalidated_AndCannotLogIn`.

## Авторизация
- Area деңгейінде: `[Authorize(Roles = "Student" | "Teacher" | "Admin")]`. Курсқа тіркелу тек Student рөліне.
- **Ашық тіркелу тек Student** рөлін береді; рөл формадан қабылданбайды (privilege escalation жоқ — тест бар). Teacher-ді тек Admin құрады; Admin — тек конфигурация арқылы (`Bootstrap:*`).
- **Ownership (IDOR-ға қарсы):** Teacher әрекеттерінің барлығы `Course.TeacherId == UserId` шартымен сүзіледі; бөтен ресурс → 404. Student деректері `StudentId == UserId` арқылы сүзіледі; тест әрекеттері болжанбайтын `PublicId` (Guid) арқылы ашылады және иесі тексеріледі.
- **Publication status:** Draft/Archived курс, тақырып, материал, тест, тапсырма Student-ке ID арқылы да ашылмайды (тест: `Student_CannotOpenDraftOrArchivedContentById`).

## CSRF
- Жаһандық `AutoValidateAntiforgeryTokenAttribute` — барлық POST/PUT/DELETE токенсіз 400 қайтарады. Antiforgery cookie: `Qadam.Antiforgery`, HttpOnly.

## XSS және студент коды
- Razor барлық мәнді HTML-encode етеді; жобада `Html.Raw` қолданылмайды. Кирилл әріптері entity-ге айналмауы үшін `WebEncoderOptions` барлық Unicode ауқымына рұқсат береді — `< > & " '` бәрібір кодталады.
- Сабақ мазмұны `LessonContentParser` арқылы құрылымдалған блоктарға бөлінеді, raw HTML рендерленбейді.
- **Студент жіберген код серверде ешқашан орындалмайды, компиляцияланбайды** — тек `<pre><code>` ішінде мәтін ретінде көрсетіледі. Браузер E2E-де `<script>alert("xss")</script>` жіберіліп, оқытушы бетінде мәтін ретінде шыққаны тексерілді (скриншот: `docs/screenshots/12-teacher-grading.png`).
- Repository/материал URL-дері тек `http`/`https` (`UrlSafety.IsSafeHttpUrl`); `javascript:` т.б. қабылданбайды. Сілтемелер `rel="noopener noreferrer"`.

## HTTP security headers (`SecurityHeadersMiddleware`)
Барлық жауапқа (қате беттері, redirect, static files):
- `Content-Security-Policy`: `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; img-src 'self' data: https:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`
- `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`
- `Permissions-Policy: camera=(), microphone=(), geolocation=(), payment=()`, `Cross-Origin-Opener-Policy: same-origin`
- Production-да HSTS + HTTPS redirect.
- Inline `<script>` жоқ — барлық JS `wwwroot/js/site.js`, `wwwroot/js/charts.js` және `wwwroot/lib/chartjs/` ішінде.

## Қателерді өңдеу
- Күтілетін бизнес-қателер (мерзім өтті, тіркелмеген және т.б.) HTTP 500 емес, қазақша хабар (400 бет немесе redirect + хабар) болып көрсетіледі (тест: `ExpectedBusinessErrors_DoNotBecomeHttp500`).
- 404/403/400 үшін `/Home/Status/{code}` — қазақша бет. Production-да stack trace көрсетілмейді.
- Identity қателері қазақшаға аударылған (`KazakhIdentityErrorDescriber`).

## Құпия деректер
- Source code және `appsettings*.json` ішінде құпиясөз/API key жоқ. Admin/demo құпиясөздері тек user-secrets немесе environment variables арқылы.
- `.gitignore`: `*.db`, `*.db-shm`, `*.db-wal`, `.env`, `bin/`, `obj/`.
- Тесттердегі құпиясөздер тек оқшауланған уақытша тест базасына арналған.
- Phase 03: `Ai:ApiKey` тек user-secrets / `Ai__ApiKey` / secret manager; `appsettings.json`-да бос. Тест кілті (`test-only-not-a-real-key`) тек тест конфигурациясында және ешқашан нақты API-ға жіберілмейді.

## Деректер базасының қауіпсіздігі
- Барлық сұраныс EF Core LINQ арқылы — параметрленген SQL; жобада raw SQL тек migration backfill-де (тұрақты мәтін, пайдаланушы енгізбейді).
- Құпиясөздер тек Identity хеші ретінде (PBKDF2) сақталады; `SecurityStamp` сессияны жою үшін қолданылады.
- Тұтастық DB деңгейінде де қорғалған: UNIQUE индекстер (enrollment, прогресс, attempt жауабы, submission revision, оқиға кілттері), `CHECK (Score >= 0)`, FK `Restrict` — оқу тарихы каскадпен жойылмайды.
- Параллель әрекеттер: тест submit — шартты `UPDATE ... WHERE IsCompleted = 0` транзакция ішінде; UNIQUE бұзылуы (`DbUpdateException`) idempotent нәтижеге айналады.
- `Data/qadam.db` Git-ке түспейді; production-да файлға тек қосымша пайдаланушысы қол жеткізуі және тұрақты backup жасалуы керек (SQLite шифрланбайды — сезімтал орта үшін дискілік шифрлау қажет).

## Phase 02: геймификация және есептер
- **XP-ті жасанды көбейтуге қарсы:** XP тек серверде, клиент мәні (userId, XP, деңгей, балл) қабылданбайды; `userId` тек cookie claim-нен. Әр марапат детерминистік `EventKey` + `UNIQUE(UserId, RuleCode, SourceId)`; refresh/қос басу/параллель сұраныс XP-ті қайталамайды (тесттер: `ParallelResourceCompletion_AwardsXpAndCourseCompletionExactlyOnce`, `ParallelPassingSubmitsOfDifferentAttempts_AwardTestXpOnce`, `ParallelGrading_AwardsAssignmentXpOnce_ToStudent`).
- **Immutable ledger:** `XpEvent` өзгерту/жою `SaveChangesAsync`-та тоқтатылады; Admin-де XP-ті қолмен өзгерту UI/endpoint жоқ (тек read-only тұтастық + idempotent reconciliation).
- **Over-posting:** рейтинг баптауы тек `optIn` және `alias` қабылдайды; формаға қосылған `UserId`, `AcknowledgedLevel`, `Points` еленеді (тест: `LeaderboardPreference_RequiresCsrf_AndIgnoresOverpostedFields`).
- **Құпиялылық:** рейтингке қатысу әдепкі **өшірулі** (opt-in); рейтингте және CSV-де email жоқ; бүркеншік атта `@` рұқсат етілмейді, ұзындығы ≤ 60.
- **IDOR (есептер):** оқытушы тек өз курстарын көреді; бөтен `CourseId`/`TestId` → 404 бетте де, CSV-де де (тест: `TeacherReports_RenderForOwnCourses_404ForForeign_AndExportSafeCsv`). Студент курс рейтингін тек тіркелген курсы үшін ашады.
- **CSV injection:** `= + - @ TAB CR` басталатын мәтін алдына `'`; RFC 4180 escaping; 5000 жол шегі.
- **Ресурс шектеуі:** есеп сұраныстары `MaxScan` 50000, кезең ≤ 366 күн, іздеу ≤ 100 таңба; жарамсыз сүзгі 500 емес, ескерту.
- **SQLite busy:** құлып қатесі (SQLite 5/6) 500 емес, 503 + `Retry-After` беті.
- **Графиктер:** Chart.js жергілікті файл (CDN жоқ), деректер `data-chart` атрибутында (Razor attribute-encode), inline script жоқ — CSP өзгерген жоқ. Иконкалар whitelist арқылы, DB мәні HTML ретінде рендерленбейді.

## Phase 03: AI
Толық қауіп моделі: [ai-security-privacy.md](ai-security-privacy.md). Қысқаша:
- Кілт тек серверде; endpoint тек HTTPS + `api.groq.com` (loopback тек `Testing` + айқын флаг); redirect өшірулі; логта header-лер редакцияланады.
- Келісімсіз AI-ға дерек жіберілмейді; аты-жөні, email, ID, құпиясөз жіберілмейді.
- Иелік тексерісі (бөтен → 404), CSRF, рөлдер, rate limit `ai` + DB квотасы, параллельдік шегі.
- AI шығысы: strict JSON Schema + серверлік валидация, ID тек сервер жиынынан, URL-ді сервер құрады, мәтін Razor encode (`_AiText`, `_AiInline`).
- AI-да құралдар жоқ: SQL, файл, команда орындай алмайды; бағаны/XP-ті өзгертпейді.

## Тәуелділіктер
`dotnet list package --vulnerable --include-transitive` (2026-12-08, Phase 03-тен кейін қайта): **осал пакет жоқ** (Qadam және Qadam.Tests). Chart.js 4.6.3 — MIT, `wwwroot/lib/chartjs/LICENSE.md`.

## Белгілі шектеулер / келесі қадамдар
- Email растау және құпиясөзді қалпына келтіру (email жіберу сервисі) Phase 01 аясынан тыс.
- 2FA жоқ.
- `style-src 'unsafe-inline'` — қолданыстағы шаблонның inline style атрибуттарына байланысты; оларды CSS класына көшіргеннен кейін алып тастауға болады.
- Rate limiter in-memory (бір инстанс үшін).
