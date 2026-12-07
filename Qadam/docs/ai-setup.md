# AI баптау (Groq)

## 1. API кілтін алу және сақтау
1. https://console.groq.com → API Keys → жаңа кілт.
2. Кілтті **тек** secret store-да сақтаңыз — `appsettings*.json`-ға, кодқа, Git-ке, скриншотқа жазбаңыз:
```bash
cd Qadam
dotnet user-secrets set "Ai:ApiKey" "<groq-кілті>"          # Development
# немесе environment variable (Production / CI):
export Ai__ApiKey="<groq-кілті>"                             # Linux/macOS
setx Ai__ApiKey "<groq-кілті>"                               # Windows
```
Кілт тек сервердегі `GroqAiProvider` ішінде `Authorization: Bearer` header-іне қойылады; браузерге, логқа, Admin бетіне шықпайды.

## 2. Конфигурация (`appsettings.json` → `Ai`)
| Кілт | Әдепкі | Мағынасы |
|---|---|---|
| `Enabled` | `false` (Development: `true`) | AI функцияларын қосу. Кілт жоқ болса беттер «AI қолжетімсіз» күйін көрсетеді |
| `Provider` | `Groq` | Қазір тек Groq |
| `BaseUrl` | `https://api.groq.com/openai/v1/` | Тек HTTPS және `AllowedHosts` ішіндегі host |
| `Model` | `openai/gpt-oss-120b` | Балама: `openai/gpt-oss-20b` (жылдамырақ, арзанырақ) |
| `ApiKey` | — | Тек secret store |
| `TimeoutSeconds` | 60 | Бір сұраныстың жалпы бюджеті (retry-ді қоса) |
| `MaxOutputTokens` | 2500 | `max_completion_tokens` жоғарғы шегі |
| `ReasoningEffort` | `low` | gpt-oss үшін `reasoning_effort`; `include_reasoning=false` |
| `StrictJsonSchema` | `true` | `false` → `json_object` режимі (серверлік валидация бәрібір қатаң) |
| `MaxRetries` | 2 | Тек 429/5xx/желі қатесінде |
| `MaxRequestsPerMinute` / `MaxRequestsPerDay` | 5 / 30 | Әр студентке, DB-да |
| `DailyTokenBudgetPerUser` | 120000 | Күндік токен бюджеті |
| `MaxConcurrentRequestsPerUser` / `MaxGlobalConcurrentRequests` | 1 / 4 | Параллельдік шегі |
| `EndpointRequestsPerMinute` | 20 | ASP.NET rate limiter (кэш сұраныстарын да қоса) |
| `MaxReanalysisPerAttempt` | 2 | Бір attempt-ті қайта талдау саны |
| `RecommendationTtlHours` | 72 | Ұсыныстың жарамдылық мерзімі |
| `TutorHistoryMessages` / `TutorMaxMessageCharacters` / `TutorMaxConversations` | 10 / 2000 / 50 | Tutor шектеулері |
| `ConsentVersion` | `2026-12` | Келісім мәтіні өзгерсе — нұсқаны ауыстырыңыз (қайта келісім сұралады) |

Іске қосу кезінде тексеріледі (`ValidateOnStart`): endpoint рұқсат етілген, Production-да `Enabled=true` болса кілт міндетті.

## 3. Тексеру
```bash
cd Qadam
dotnet run -- --ai-smoke
```
Синтетикалық деректермен 6 қадам: health, error-analysis, recommendation, study-plan, tutor, prompt-injection.
DB-ға жазбайды, веб-сервер іске қосылмайды. Exit code: `0` — барлығы PASS, `1` — қате бар, `2` — кілт конфигурацияланбаған (SKIPPED).

Admin интерфейсінде: **Admin → AI мониторинг → «Provider байланысын тексеру»** (бір шағын сұраныс, квотаға есептеледі).

## 4. Production ескертпелері
- Кілтті secret manager (Azure Key Vault, AWS Secrets Manager т.б.) арқылы беріңіз; ротация — жаңа кілт → қайта іске қосу.
- Groq деректерді әдепкіде inference үшін сақтамайды, бірақ логтар 30 күнге дейін сақталуы мүмкін; Zero Data Retention — бөлек келісіммен ([ai-security-privacy.md](ai-security-privacy.md)).
- Бір серверлік SQLite орнатуы үшін квота мен параллельдік DB арқылы дұрыс жұмыс істейді; бірнеше инстанс болса, жалпы DB қажет.
- Логтарда тек санат, HTTP статус, ұзақтық жазылады (`RedactLoggedHeaders`), prompt пен жауап мәтіні жазылмайды.
