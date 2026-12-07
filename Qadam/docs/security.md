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
- Inline `<script>` жоқ — барлық JS `wwwroot/js/site.js` ішінде.

## Қателерді өңдеу
- Күтілетін бизнес-қателер (мерзім өтті, тіркелмеген және т.б.) HTTP 500 емес, қазақша хабар (400 бет немесе redirect + хабар) болып көрсетіледі (тест: `ExpectedBusinessErrors_DoNotBecomeHttp500`).
- 404/403/400 үшін `/Home/Status/{code}` — қазақша бет. Production-да stack trace көрсетілмейді.
- Identity қателері қазақшаға аударылған (`KazakhIdentityErrorDescriber`).

## Құпия деректер
- Source code және `appsettings*.json` ішінде құпиясөз/API key жоқ. Admin/demo құпиясөздері тек user-secrets немесе environment variables арқылы.
- `.gitignore`: `*.db`, `*.db-shm`, `*.db-wal`, `.env`, `bin/`, `obj/`.
- Тесттердегі құпиясөздер тек оқшауланған уақытша тест базасына арналған.

## Деректер базасының қауіпсіздігі
- Барлық сұраныс EF Core LINQ арқылы — параметрленген SQL; жобада raw SQL тек migration backfill-де (тұрақты мәтін, пайдаланушы енгізбейді).
- Құпиясөздер тек Identity хеші ретінде (PBKDF2) сақталады; `SecurityStamp` сессияны жою үшін қолданылады.
- Тұтастық DB деңгейінде де қорғалған: UNIQUE индекстер (enrollment, прогресс, attempt жауабы, submission revision, оқиға кілттері), `CHECK (Score >= 0)`, FK `Restrict` — оқу тарихы каскадпен жойылмайды.
- Параллель әрекеттер: тест submit — шартты `UPDATE ... WHERE IsCompleted = 0` транзакция ішінде; UNIQUE бұзылуы (`DbUpdateException`) idempotent нәтижеге айналады.
- `Data/qadam.db` Git-ке түспейді; production-да файлға тек қосымша пайдаланушысы қол жеткізуі және тұрақты backup жасалуы керек (SQLite шифрланбайды — сезімтал орта үшін дискілік шифрлау қажет).

## Тәуелділіктер
`dotnet list package --vulnerable --include-transitive` (2026-12-07): **осал пакет жоқ** (Qadam және Qadam.Tests).

## Белгілі шектеулер / келесі қадамдар
- Email растау және құпиясөзді қалпына келтіру (email жіберу сервисі) Phase 01 аясынан тыс.
- 2FA жоқ.
- `style-src 'unsafe-inline'` — қолданыстағы шаблонның inline style атрибуттарына байланысты; оларды CSS класына көшіргеннен кейін алып тастауға болады.
- Rate limiter in-memory (бір инстанс үшін).
