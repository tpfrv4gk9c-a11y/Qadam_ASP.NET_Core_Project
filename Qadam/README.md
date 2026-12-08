# Qadam — AI және ойындандыруы бар әмбебап білім беру платформасы

Qadam — бағдарламалауды қазақ тілінде үйретуге арналған веб-платформа (LMS): курстар, сабақтар, тесттер, практикалық тапсырмалар,
XP/деңгей/жетістіктер, оқытушы аналитикасы және AI көмекші. ASP.NET Core MVC негізіндегі модульдік монолит.

## Технологиялар
- .NET 10 (SDK 10.0.401, `global.json`), ASP.NET Core MVC + Areas (Student / Teacher / Admin), Razor Views
- Entity Framework Core 10 + SQLite, ASP.NET Core Identity
- AI: Groq (`openai/gpt-oss-120b`, OpenAI-compatible Chat Completions, strict JSON Schema), typed `HttpClient`
- Front-end: фреймворксіз CSS design system (`wwwroot/css`: tokens, base, components, layout, pages, ai) және vanilla JS;
  Chart.js 4.6.3 және қаріптер (Inter, Fira Code — SIL OFL) жергілікті, интернетсіз жұмыс істейді
- Тесттер: xUnit (unit + `WebApplicationFactory` integration), браузер E2E: Playwright-core + жүйелік Chrome

## Негізгі функционалдар
- **Рөлдер мен профиль:** тіркелу (тек Student), кіру/шығу, lockout, rate limit; Teacher аккаунтын Admin құрады.
- **Курстар:** каталог (іздеу, санат, деңгей, сұрыптау, беттеу), курс беті, тіркелу; Teacher — курс/тақырып/материал CRUD, рет, жариялау/архив.
- **Сабақтар:** курс мазмұны (sidebar), код блоктары және көшіру, алдыңғы/келесі сабақ, аяқтау және нақты прогресс.
- **Тесттер:** сервер уақытына негізделген таймер, сұрақ навигациясы, тапсыруды растау; дұрыс жауаптар аяқталғанға дейін браузерге жіберілмейді; нәтиже, түсіндірмелер, алынған XP.
- **Тапсырмалар:** мәтін / код / repository URL, нұсқалар тарихы, оқытушы бағасы мен пікірі, қайта тапсыру (код серверде орындалмайды).
- **Ойындандыру:** XP ledger (материал +10, тесттен алғаш өту +30, тапсырма ≥ 60% +40, курс +50), деңгей, 17 жетістік, streak (Asia/Almaty), рейтинг (барлық уақыт / апта / курс, өз еркімен қатысу).
- **Аналитика:** үш рөлге dashboard; бес есеп — курс прогресі, тест нәтижелері, студент белсенділігі (heatmap), XP және жетістіктер, оқытушы жиынтығы; сүзгілер, беттеу, CSV экспорт (формула инъекциясынан қорғалған).
- **AI (Groq):** тест қателерін талдау, материалдарды жеке ұсыну («Жүйелік ұсыным — AI емес» fallback-імен), AI Tutor, 7 күндік оқу жоспары; келісім, квота, кэш, шығыс валидациясы, Admin AI мониторинг (күйлер: өшірулі, конфигурацияланбаған, тексерілмеген, қолжетімді, кілт жарамсыз, лимит, provider қолжетімсіз). AI бағаны, XP-ті, деңгейді өзгертпейді.
- **Интерфейс:** Light/Dark режим (таңдау сақталады, жыпылықтамайды), жиылатын sidebar, мобильді drawer, responsive (360–1920px), пернетақта навигациясы, `prefers-reduced-motion`.

## Іске қосу (Development)
```powershell
cd Qadam
dotnet tool restore
dotnet restore
dotnet user-secrets set "Bootstrap:AdminEmail" "admin@qadam.local"
dotnet user-secrets set "Bootstrap:AdminPassword" "<күшті-құпиясөз>"
dotnet user-secrets set "Seed:TeacherPassword" "<күшті-құпиясөз>"
dotnet run
```
Development режимі migration-дарды автоматты қолданады және demo контентті (6 курс) жүктейді. Demo оқытушы: `teacher@qadam.local`.

### Admin bootstrap
Admin аккаунты тек `Bootstrap:AdminEmail` және `Bootstrap:AdminPassword` конфигурациясынан құрылады (user-secrets немесе
`Bootstrap__AdminEmail` / `Bootstrap__AdminPassword` environment variables). Құпиясөздер кодта және `appsettings*.json` ішінде сақталмайды.

### Database
- SQLite файлы: `Data/qadam.db` (Git-ке қосылмайды). Production-да `ConnectionStrings__DefaultConnection` арқылы беріңіз.
- Migration: `dotnet ef database update` (немесе `Database__ApplyMigrationsOnStartup=true`).
- Schema өзгерер алдында базаның (WAL/SHM-мен бірге) backup-ын жасаңыз; кейбір migration-дар SQLite кестесін қайта құрады.

### AI API кілтін қосу
Кілт жоқ болса сайт толық жұмыс істейді: AI беттерінде «Кешірім өтінеміз, жасанды интеллект (AI) қазір жұмыс істеп тұрған жоқ.» хабарламасы
шығады, Groq-қа сұраныс жіберілмейді, жүйелік ұсыным «AI емес» деп белгіленеді. Кілтті қосу (жаңа код қажет емес):
```powershell
dotnet user-secrets set "Ai:ApiKey" "<GROQ_API_KEY>"
dotnet user-secrets set "Ai:Enabled" "true"
dotnet run -- --ai-smoke      # синтетикалық деректермен нақты Groq тексерісі
```
Production: `Ai__ApiKey`, `Ai__Enabled=true` environment variables. Кілт тек серверде қолданылады (браузерге, логқа, Admin бетіне шықпайды);
үлгі мәндер (мысалы, `<GROQ_API_KEY>`) нақты кілт ретінде қабылданбайды. Күйді Admin → «AI мониторинг» бетінен тексеріңіз.

### Production publish
```powershell
dotnet publish Qadam.csproj -c Release -o publish
# ASPNETCORE_ENVIRONMENT=Production, ConnectionStrings__DefaultConnection, Bootstrap__*, (қажет болса) Ai__*
```
Production-да HSTS және `Secure` cookie қосулы, demo аккаунттар мен demo контент құрылмайды, AI кілтсіз де қосымша іске қосылады.
Production тек HTTPS арқылы жұмыс істейді (кіру/тіркелу формалары HTTP-де ашылмайды). TLS-ті reverse proxy (nginx, IIS, Caddy) аяқтаса,
`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` қойыңыз.

## Тесттер
```powershell
cd Qadam
dotnet test Qadam.slnx -c Release
```
200 тест, әрқайсысы оқшауланған SQLite базасында; AI тесттері fake provider / mocked HTTP handler арқылы (нақты API шақырылмайды).

Браузер E2E (`tools/browser-e2e`, `npm install`; Chrome қажет). Қосымшаны уақытша базамен іске қосып, admin credentials-ты environment variables арқылы беріңіз:
```powershell
$env:QADAM_E2E_ADMIN_EMAIL="..."; $env:QADAM_E2E_ADMIN_PASSWORD="..."
node run.mjs        # негізгі сценарий, AI өшірулі: курс → сабақ → XP → тест → AI қолжетімсіз → тапсырма → бағалау → 5 есеп → тақырып/mobile
node phase02.mjs    # XP, жетістіктер, рейтинг, есептер, CSV
node phase03.mjs    # AI беттері: тек Testing ортасында, жергілікті mock-groq.mjs серверімен (нақты Groq емес)
```
Скриншоттар әдепкіде ОЖ уақытша каталогына сақталады (`QADAM_SHOTS_DIR` арқылы өзгертуге болады).

## Қалған шектеулер
- Нақты Groq API-мен тексеріс жүргізілмеген (жарамды кілт берілмеген); AI жауабы streaming емес, тек Groq provider.
- Email растау, құпиясөзді email арқылы қалпына келтіру, 2FA, файл жүктеу жоқ.
- Курс санаттарын басқаратын UI жоқ (санаттар Development seed арқылы).
- SQLite бір серверлік орнатуға арналған; каталог іздеуі кирилл әріптерінде регистрге сезімтал.
- Мерзімдер UTC бойынша көрсетіледі (streak/апта шекаралары — `Gamification:TimeZoneId`).
- Тексерілмеген: Safari/Firefox, нақты мобильді құрылғылар, screen reader.

## Авторлық ақпарат
Жоба: «AI және ойындандыруы бар әмбебап білім беру платформасы» (Qadam). Репозиторий авторы — Nurlybek (Git тарихы бойынша).
Үшінші тарап компоненттері: Chart.js (MIT), Inter және Fira Code қаріптері (SIL Open Font License 1.1, `wwwroot/fonts`).
