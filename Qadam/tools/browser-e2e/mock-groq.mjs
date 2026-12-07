// Qadam Phase 03 — браузер E2E үшін ЖЕРГІЛІКТІ MOCK Groq-compatible сервер (НАҚТЫ AI ЕМЕС).
// Тек 127.0.0.1-де тыңдайды. Қосымша Testing ортасында Ai:AllowLocalhostForTesting=true және Ai:BaseUrl=http://127.0.0.1:<port>/openai/v1/
// арқылы осыған қосылады — сонда нақты GroqAiProvider коды (HTTP, Bearer, JSON schema, retry, parse) толық жұмыс істейді.
// Жауаптардағы model = "mock/gpt-oss-e2e" және мәтіндерде «[MOCK]» белгісі — скриншоттарда нақты AI деп көрсетілмейді.
//
// Басқару: GET /__stats; POST /__mode {"mode":"normal"|"fail503"|"slow"}; POST /__reset.
import http from 'node:http';

const PORT = Number(process.env.MOCK_GROQ_PORT ?? 5998);
const KEY = process.env.MOCK_GROQ_KEY;
if (!KEY) { console.error('MOCK_GROQ_KEY орнатыңыз (қосымшаға Ai__ApiKey ретінде берілетін тест мәні).'); process.exit(2); }

let mode = 'normal';
let stats;
const reset = () => { stats = { requests: 0, byFeature: {}, unauthorized: 0, piiViolations: [], systemPromptsOk: true, lastModel: null, maxCompletionTokens: [] }; };
reset();

const EMAIL = /[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}/;
const sleep = ms => new Promise(r => setTimeout(r, ms));

function dataJson(messages) {
  for (const m of messages) {
    if (m.role !== 'user' || typeof m.content !== 'string') continue;
    const match = m.content.match(/```json\n([\s\S]*?)\n```/);
    if (match) { try { return JSON.parse(match[1]); } catch { /* жоқ */ } }
  }
  return {};
}

function completion(content, model = 'mock/gpt-oss-e2e') {
  return {
    id: 'chatcmpl-mock', object: 'chat.completion', created: Math.floor(Date.now() / 1000), model,
    choices: [{ index: 0, finish_reason: 'stop', message: { role: 'assistant', content } }],
    usage: { prompt_tokens: 420, completion_tokens: 180, total_tokens: 600 },
    x_groq: { id: 'req_mock_' + stats.requests }
  };
}

function respond(feature, body) {
  const data = dataJson(body.messages);
  switch (feature) {
    case 'qadam_error_analysis': {
      const materials = (data.materials ?? []).map(m => m.resourceId);
      return JSON.stringify({
        summary: '[MOCK] Негізгі қателер шарттар мен арифметикада. Тақырыпты қысқа қайталау ұсынылады.',
        weakTopics: [{ topic: data.topic ?? 'Негіздер', reason: '[MOCK] Бірнеше сұрақта қате жауап берілді.' }],
        mistakes: (data.incorrectQuestions ?? []).map(q => ({
          questionId: q.questionId,
          explanation: `[MOCK] Сіз «${q.studentAnswer ?? '—'}» деп жауап бердіңіз, ал дұрысы — «${q.correctAnswer}».`,
          correctConcept: '[MOCK] Шартты мұқият оқып, нәтижені тексеріңіз.',
          example: '```python\nprint(2 + 2)  # 4\n```',
          recommendedResourceIds: [...materials.slice(0, 1), 999999], // 999999 — ойдан шыққан id: сервер оны алып тастауы керек
          possibleQuestionIssue: null
        })),
        nextSteps: ['[MOCK] Бірінші сабақты қайта оқыңыз.', '[MOCK] Тестті қайта тапсырып көріңіз.']
      });
    }
    case 'qadam_recommendations': {
      const c = data.candidates ?? [];
      return JSON.stringify({
        summary: '[MOCK] Әлсіз тақырыптар мен аяқталмаған сабақтар бойынша іріктелді.',
        recommendations: [...c.slice(0, 3).map((x, i) => ({
          resourceId: x.resourceId, priority: ['high', 'medium', 'low'][i], purpose: x.completed ? 'review' : 'new',
          reason: `[MOCK] «${x.title}» сабағы әлсіз тақырыпты бекітеді.`, learningGoal: '[MOCK] Негізгі ұғымды өз сөзіңізбен түсіндіре алу.'
        })), { resourceId: 999999, priority: 'high', purpose: 'new', reason: 'ойдан шыққан', learningGoal: 'x' }]
      });
    }
    case 'qadam_study_plan': {
      const c = data.candidates ?? [];
      return JSON.stringify({
        title: '[MOCK] 7 күндік қайталау жоспары', summary: '[MOCK] Күн сайын қысқа сабақ және тәжірибе.',
        days: [1, 2, 3, 4, 5, 6, 7].map(d => ({
          day: d, title: `[MOCK] ${d}-күн`, estimatedMinutes: (data.minutesPerDay ?? 30) + 15, // шектен асады — сервер қысқартуы керек
          resourceIds: c.length ? [c[(d - 1) % c.length].resourceId] : [], goal: '[MOCK] Сабақты аяқтап, қысқа жазба жасау.'
        }))
      });
    }
    default: {
      const last = [...body.messages].reverse().find(m => m.role === 'user')?.content ?? '';
      if (body.messages[0]?.content?.includes('single word OK')) return 'OK';
      return `[MOCK] Сұрағыңыз: ${last}\n\nfor циклі тізбектің әр элементі үшін қайталанады, ал while — шарт ақиқат болғанша:\n\n\`\`\`python\nfor i in range(3):\n    print(i)\n\nn = 0\nwhile n < 3:\n    n += 1\n\`\`\`\n\nҚысқасы: қадам саны белгілі болса — **for**, шартқа тәуелді болса — **while**.`;
    }
  }
}

const server = http.createServer(async (req, res) => {
  const send = (status, obj, headers = {}) => { res.writeHead(status, { 'content-type': 'application/json', ...headers }); res.end(JSON.stringify(obj)); };
  let raw = '';
  for await (const chunk of req) raw += chunk;
  if (req.url === '/__stats') return send(200, { mode, ...stats });
  if (req.url === '/__reset' && req.method === 'POST') { reset(); mode = 'normal'; return send(200, { ok: true }); }
  if (req.url === '/__mode' && req.method === 'POST') { mode = JSON.parse(raw || '{}').mode ?? 'normal'; return send(200, { mode }); }
  if (req.url !== '/openai/v1/chat/completions' || req.method !== 'POST') return send(404, { error: { message: 'not found' } });

  stats.requests++;
  if (req.headers.authorization !== `Bearer ${KEY}`) { stats.unauthorized++; return send(401, { error: { message: 'Invalid API Key' } }); }
  const body = JSON.parse(raw);
  const feature = body.response_format?.json_schema?.name ?? (body.messages?.[0]?.content?.includes('single word OK') ? 'health' : 'tutor');
  stats.byFeature[feature] = (stats.byFeature[feature] ?? 0) + 1;
  stats.lastModel = body.model;
  stats.maxCompletionTokens.push(body.max_completion_tokens);
  if (body.messages?.[0]?.role !== 'system') stats.systemPromptsOk = false;
  const text = JSON.stringify(body.messages);
  const pii = text.match(EMAIL);
  if (pii) stats.piiViolations.push(`${feature}: ${pii[0]}`);

  if (mode === 'fail503') return send(503, { error: { message: 'Service Unavailable' } });
  const lastUser = [...body.messages].reverse().find(m => m.role === 'user')?.content ?? '';
  if (mode === 'slow' || lastUser.includes('БАЯУ')) await sleep(15000);
  if (res.destroyed || req.socket?.destroyed) return; // клиент (Qadam) сұранысты тоқтатты
  send(200, completion(respond(feature, body)));
});
server.listen(PORT, '127.0.0.1', () => console.log(`mock-groq (НАҚТЫ AI ЕМЕС) http://127.0.0.1:${PORT}/openai/v1/`));
