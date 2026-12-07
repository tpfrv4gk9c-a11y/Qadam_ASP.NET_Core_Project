# AI қауіпсіздігі және құпиялылық

## Қауіп моделі және қорғаныс
| Қауіп | Қорғаныс | Дәлел (тест) |
|---|---|---|
| API кілтінің ағуы | Тек user-secrets / env / secret manager; тек серверде Bearer header; логта header-лер редакцияланады; Admin бетінде мәні жоқ; қате хабарлары тұрақты мәтін (provider денесі кірмейді) | `NonRetryableErrors_FailOnce_WithSafeMessage`, `AdminAiPage_ShowsAggregatesWithoutKeyOrContent`, secret audit |
| Endpoint ауыстыру (SSRF / кілтті бөтен серверге жіберу) | `BaseUrl` тек HTTPS + `AllowedHosts`; loopback тек `Testing` ортасында және `AllowLocalhostForTesting=true` болса; redirect өшірулі | `EndpointManipulation_IsRefused_WithoutSendingTheKey` (4), `LoopbackEndpoint_IsAllowedOnlyInTestingWithExplicitFlag` |
| IDOR (бөтен attempt/сұхбат/ұсыныс) | userId тек claim-нен; барлық сұраныс `UserId == current` сүзгісімен; бөтен → 404 | `ForeignResources_AreNotFound_ViaHttp`, `ErrorAnalysis_ForeignOrIncompleteAttempt_IsNotFound`, `Tutor_StoresHistory_KeepsServerRoles_AndIsOwnerOnly` |
| CSRF | Барлық POST `[ValidateAntiForgeryToken]` | `AiPosts_RequireAntiforgeryToken` |
| Рөлдер | `[Authorize(Roles="Student")]` / `Admin`; Teacher AI беттеріне кірмейді | `CrossRole_AccessIsDenied` |
| Overposting | Рөл, conversation иесі, purpose, URL клиенттен қабылданбайды | `ForeignResources_AreNotFound_ViaHttp` (бөтен `conversationId`) |
| Prompt injection (сабақ мәтіні, студент жауабы, Tutor хабарламасы) | System prompt бөлек; деректер «UNTRUSTED DATA» JSON блогында; AI-да құралдар жоқ (SQL/файл/команда мүмкін емес); шығыс валидацияланады; рөлдерді сервер қояды | `Body_NeverForwardsClientSystemRole_AsSystem`, `Tutor_StoresHistory_KeepsServerRoles...`, smoke `prompt-injection` |
| Hallucination (ойдан шыққан ID/URL) | Тек сервер берген ID жиыны; URL-ді сервер құрады; көрсету кезінде қайта тексеріледі (архивтелген материал көрсетілмейді) | `ErrorAnalysis_Completes_DropsHallucinatedIds...`, `Recommendations_AcceptOnlyServerCandidates`, `Recommendations_ArchivedResource_Expires`, E2E (999999) |
| XSS (AI жауабы немесе студент мәтіні) | `_AiText`/`_AiInline`: тек сегменттер, Razor encode; CSP `script-src 'self'` | `TutorAnswer_IsHtmlEncoded`, `InlineText_SplitsBoldAndCode_WithoutInterpretingHtml`, E2E |
| Шығын/abuse | DB квотасы (минут/күн/токен), параллельдік (студент/жалпы), endpoint rate limit, ұзындық шектері, кэш | `AiQuotaTests` (4), `Tutor_RejectsTooLongMessage...` |
| Бағаны/XP-ті AI арқылы өзгерту | AI attempt/XP кестелеріне жазбайды; тек оқиды | `ErrorAnalysis_Completes_..._AndDoesNotChangeScoreOrXp`, `Recommendations_CacheOpenDismissAndOwnership` (XP өзгермейді) |
| Тест кезінде көшіру | Белсенді attempt бар болса Tutor жабық | `Tutor_RejectsTooLongMessage_AndBlocksDuringActiveTest` |
| Жауап көлемі / ілініп қалу | 1 MB bounded read, `finish_reason=length` → Truncated, timeout бюджеті, restart-та Pending → Expired | `OversizedResponse_IsRejected`, `Timeout_IsCategorized_AndNotRetried`, `StalePending_IsExpired...` |

## Деректерді азайту (data minimization)
**Сыртқы provider-ге жіберілетіні:** курс/тақырып/тест атаулары, балл, қате сұрақтардың мәтіні мен нұсқалары, студенттің таңдаған және дұрыс жауабы, оқытушы түсіндірмесі, жарияланған материалдардың қысқаша мазмұны (код блоктарынсыз, ≤ 220 таңба), прогресс пайыздары, әлсіз тақырып атаулары, Tutor-да — студент жазған хабарламалар.

**Жіберілмейтіні:** аты-жөні, email, пайдаланушы ID, құпиясөз/хеш, IP, оқытушының жеке деректері, басқа студенттердің деректері, тапсырма жауаптарының мәтіні, XP/рейтинг, ішкі DB ID-лер (тек материал/сұрақ ID — валидация үшін).
E2E-де mock provider әр сұраныста email үлгісін іздеді — 0 сәйкестік; `ErrorAnalysis_Context_UsesSnapshotAndContainsNoPersonalData` тесті email, user ID, teacher ID жоқтығын тексереді.

Tutor бетінде ескерту: «Құпиясөз, email, телефон сияқты жеке деректерді жазбаңыз».

## Келісім (consent)
- `UserProfile.AiConsentAt` + `AiConsentVersion`; нұсқа `Ai:ConsentVersion`-мен сәйкес келмесе — қайта сұралады.
- Келісімсіз ешқандай AI сұранысы жіберілмейді (`WithoutConsent_NoDataIsSent`, E2E 4–6).
- Келісімді кез келген уақытта қайтаруға болады; AI-сыз барлық оқу функциялары жұмыс істейді.

## Сақтау және жою
| Дерек | Қайда | Жою |
|---|---|---|
| Tutor хабарламалары | `AiMessages` | Студент сұхбатты өшіреді → физикалық жойылады (cascade) |
| Талдаулар, ұсыныстар, жоспарлар | `AiAnalyses`, `Recommendations`, `AiStudyPlans` | Тарих ретінде сақталады (Expired/Dismissed) |
| Usage журналы | `AiUsageLogs` | Мазмұнсыз (prompt/жауап жоқ) — тек санат, токен, уақыт |
| Groq жағында | Groq құжаттамасы бойынша inference деректері әдепкіде сақталмайды; логтар 30 күнге дейін сақталуы мүмкін; ZDR — бөлек келісім | Qadam басқармайды |

Оқытушы студенттердің AI чаттары мен талдау мәтіндерін **көрмейді** — тек DB-дағы тест жауаптарының агрегаты. Admin тек агрегат статистиканы көреді.

## Белгілі шектеулер
- Prompt injection-ді толық жою мүмкін емес; негізгі қорғаныс — авторизация, құралсыз AI және шығыс валидациясы. Tutor мәтіндік жауабы мазмұны бойынша тексерілмейді (тек көлем мен рендеринг қауіпсіздігі).
- Groq-тың деректер саясаты — сыртқы тарап; production алдында ұйымның құқықтық талаптарымен салыстыру керек.
- Бір инстанстық SQLite үшін жобаланған квота механизмі.
