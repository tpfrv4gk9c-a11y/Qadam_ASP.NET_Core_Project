// Qadam Phase 03 — AI & Personalized Learning: нақты браузердегі E2E (Playwright-core + жүйелік Chrome).
// AI provider — ЖЕРГІЛІКТІ MOCK (mock-groq.mjs), НАҚТЫ Groq ЕМЕС. Қосымша Testing ортасында, бос уақытша базамен іске қосылады — README.md, «Тесттер» бөлімі.
// Credentials тек environment variables арқылы; скриншоттарда құпия мән жоқ.
import { chromium } from 'playwright-core';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const B = process.env.QADAM_BASE_URL ?? 'http://localhost:5299';
const MOCK = process.env.MOCK_GROQ_URL ?? 'http://127.0.0.1:5998';
const MOCK_KEY = process.env.MOCK_GROQ_KEY;
const ADMIN_EMAIL = process.env.QADAM_E2E_ADMIN_EMAIL, ADMIN_PASSWORD = process.env.QADAM_E2E_ADMIN_PASSWORD;
if (!ADMIN_EMAIL || !ADMIN_PASSWORD || !MOCK_KEY) { console.error('QADAM_E2E_ADMIN_EMAIL, QADAM_E2E_ADMIN_PASSWORD, MOCK_GROQ_KEY орнатыңыз.'); process.exit(2); }
const SHOTS = (process.env.QADAM_SHOTS_DIR ?? path.join(os.tmpdir(), 'qadam-e2e', 'shots-phase03')).replace(/[/]?$/, '/');
fs.mkdirSync(SHOTS, { recursive: true });
const stamp = Date.now().toString().slice(-6);
const PASS = 'E2eStrong2026A';
const teacherEmail = `p3.teacher.${stamp}@qadam.local`;
const studentEmail = `p3.student.${stamp}@qadam.local`;
const student2Email = `p3.student2.${stamp}@qadam.local`;
const courseTitle = `AI курсы ${stamp}`;
const log = (...a) => console.log(new Date().toISOString().slice(11, 19), ...a);
const problems = [], checks = [], aborted = [];
const check = (ok, message) => { checks.push(`${ok ? 'OK  ' : 'FAIL'} ${message}`); if (!ok) problems.push('Тексеріс сәтсіз: ' + message); };

const mock = {
  stats: async () => (await fetch(MOCK + '/__stats')).json(),
  mode: async m => fetch(MOCK + '/__mode', { method: 'POST', body: JSON.stringify({ mode: m }) }),
  reset: async () => fetch(MOCK + '/__reset', { method: 'POST' })
};
await mock.reset();

const browser = await chromium.launch({ channel: 'chrome', headless: true });
async function newPage(opts = {}) {
  const ctx = await browser.newContext({ viewport: { width: 1366, height: 900 }, locale: 'kk-KZ', permissions: ['clipboard-read', 'clipboard-write'], ...opts });
  const page = await ctx.newPage();
  page.on('dialog', d => { if (d.type() !== 'confirm') problems.push(`Күтілмеген ${d.type()} диалогы (XSS?): ${d.message()}`); d.accept(); });
  page.on('pageerror', e => problems.push(`JS error ${page.url()}: ${e.message}`));
  page.on('console', m => { if (m.type() === 'error' && !m.text().includes('net::ERR_') && !m.text().includes('status of 404')) problems.push(`console ${page.url()}: ${m.text()}`); });
  page.on('requestfailed', r => (r.failure()?.errorText === 'net::ERR_ABORTED' ? aborted : problems).push(`network ${r.failure()?.errorText} ${r.url()}`));
  page.on('response', r => { if (r.status() >= 500 || (r.status() === 404 && r.request().resourceType() !== 'document')) problems.push(`HTTP ${r.status()} ${r.url()}`); });
  return page;
}
async function shot(page, name, fullPage = false) { await page.screenshot({ path: SHOTS + name + '.png', fullPage }); }
async function has(page, text) { return (await page.content()).includes(text); }
async function expectText(page, text) { if (!(await has(page, text))) throw new Error(`"${text}" табылмады: ${page.url()}`); }
async function login(page, email, password) {
  await page.goto(B + '/Account/Login');
  await page.fill('#Email', email); await page.fill('#Password', password);
  await Promise.all([page.waitForLoadState('load'), page.click('button.auth-submit')]);
}
async function register(page, name, email) {
  await page.goto(B + '/Account/Register');
  await page.fill('#FullName', name); await page.fill('#Email', email);
  await page.fill('#Password', PASS); await page.fill('#ConfirmPassword', PASS);
  await Promise.all([page.waitForNavigation(), page.click('button.auth-submit')]);
}
// Растау қажет формалар (data-confirm) сайттың өз модаль терезесі арқылы расталады.
const submitIn = async (page, formSel) => {
  const form = page.locator(formSel).first();
  if ((await form.getAttribute('data-confirm')) === null)
    return Promise.all([page.waitForNavigation(), form.locator('button[type=submit]').first().click()]);
  await form.locator('button[type=submit]').first().click();
  return Promise.all([page.waitForNavigation(), page.locator('dialog.modal[open] [data-confirm-ok]').click()]);
};
async function takeTest(page, courseId, pass) {
  await page.goto(`${B}/Student/Learning/Course/${courseId}`);
  await Promise.all([page.waitForNavigation(), page.locator('form[action*="/Student/Tests/Start"] button').first().click()]);
  await page.locator('label', { hasText: pass ? /^\s*4\s*$/ : /^\s*3\s*$/ }).locator('input').check();
  await page.locator('label', { hasText: pass ? 'Дұрыс' : 'Жалған' }).locator('input').first().check();
  await submitIn(page, 'form[action*="/Student/Tests/Submit"]');
  return page.url();
}
async function enroll(page) {
  await page.goto(`${B}/Courses?search=${encodeURIComponent(courseTitle)}`);
  await page.locator('article.course-card', { hasText: courseTitle }).locator('a.text-link').click(); await page.waitForLoadState();
  await Promise.all([page.waitForNavigation(), page.locator('form[action="/Courses/Enroll"] button').click()]);
}
async function overflow(page, width = 390) { return page.evaluate(w => Math.max(document.documentElement.scrollWidth, window.innerWidth) - w, width); }
let step = 0; const S = (m) => log(`${String(++step).padStart(2, '0')}.`, m);

// ================= Setup: admin → teacher → course =================
const admin = await newPage();
S('Admin кіреді, оқытушы құрады');
await login(admin, ADMIN_EMAIL, ADMIN_PASSWORD);
await admin.goto(B + '/Admin/Users/CreateTeacher');
await admin.fill('#FullName', 'AI Оқытушы'); await admin.fill('#Email', teacherEmail); await admin.fill('#Password', PASS);
await submitIn(admin, 'form[action$="CreateTeacher"]');

const teacher = await newPage();
S('Оқытушы курс, тақырып, 3 сабақ, 2 сұрақты тест құрып, жариялайды');
await login(teacher, teacherEmail, PASS);
await teacher.goto(B + '/Teacher/Courses/Create');
await teacher.fill('#Title', courseTitle);
await teacher.fill('#ShortDescription', 'AI функцияларын тексеретін синтетикалық курс');
await teacher.fill('#Description', 'Phase 03 E2E сценарийі үшін құрылған курс.');
await teacher.selectOption('#CategoryId', { index: 1 });
await submitIn(teacher, 'form.form-panel');
await teacher.goto(B + '/Teacher/Courses');
const manageHref = await teacher.locator('tr, article, .card').filter({ hasText: courseTitle }).first().locator('a[href*="/Teacher/Content/Manage"]').first().getAttribute('href');
const courseId = Number(new URL(B + manageHref).searchParams.get('courseId'));
await teacher.goto(B + manageHref);
await teacher.locator('form[action$="AddTopic"] [name=Title]').fill('Арифметика және логика');
await submitIn(teacher, 'form[action$="AddTopic"]');
for (const [title, body] of [['Қосу амалы', 'Қосу: 2 + 2 = 4.\n- мысал'], ['Логикалық мәндер', 'True және False.\n- мысал'], ['Шарттар', 'if операторы.\n- мысал']]) {
  await teacher.locator('summary', { hasText: 'Материал қосу' }).first().click();
  await teacher.locator('form[action$="AddResource"] [name=Title]').fill(title);
  await teacher.locator('form[action$="AddResource"] [name=Content]').fill(body);
  await submitIn(teacher, 'form[action$="AddResource"]');
}
for (let i = 0; i < 6; i++) {
  const f = teacher.locator('form[action$="SetTopicStatus"], form[action$="SetResourceStatus"]').filter({ hasText: 'Жариялау' }).first();
  if (!(await f.count())) break;
  await Promise.all([teacher.waitForNavigation(), f.locator('button').click()]);
}
await teacher.goto(`${B}/Teacher/Tests?courseId=${courseId}`);
await teacher.locator('form[action$="/Create"] [name=Title]').fill('Логика тесті');
await teacher.locator('form[action$="/Create"] [name=PassingPercentage]').fill('50');
await teacher.locator('form[action$="/Create"] [name=TimeLimitMinutes]').fill('10');
const topicSelect = teacher.locator('form[action$="/Create"] select[name=TopicId]');
if (await topicSelect.count()) await topicSelect.selectOption({ index: 1 });
await submitIn(teacher, 'form[action$="/Create"]');
if (!teacher.url().includes('/Tests/Manage')) await teacher.goto(B + await teacher.locator('a[href*="/Teacher/Tests/Manage"]').first().getAttribute('href'));
await teacher.fill('#Text', '2 + 2 нешеге тең?');
await teacher.fill('[name="Options[0]"]', '3'); await teacher.fill('[name="Options[1]"]', '4');
await teacher.check('input[name=CorrectOptionIndex][value="1"]');
await submitIn(teacher, 'form[action$="AddQuestion"]');
await teacher.fill('#Text', 'Python-да True — логикалық мән.');
await teacher.selectOption('#Type', 'TrueFalse');
await teacher.check('input[name=TrueFalseAnswer][value="true"]');
await submitIn(teacher, 'form[action$="AddQuestion"]');
await submitIn(teacher, 'form[action$="/Publish"]');
await teacher.goto(B + '/Teacher/Courses');
await Promise.all([teacher.waitForNavigation(), teacher.locator('tr, article, .card').filter({ hasText: courseTitle }).first().locator('form[action$="/Publish"] button').click()]);

// ================= Student =================
const student = await newPage();
S('Студент тіркеліп, курсқа жазылады, бір сабақты аяқтайды');
await register(student, 'Айгерім Нұрланқызы', studentEmail);
await enroll(student);
await student.goto(`${B}/Student/Learning/Course/${courseId}`);
const lessonHrefs = await student.locator('a[href*="/Student/Learning/Resource/"]').evaluateAll(as => [...new Set(as.map(a => a.getAttribute('href')))]);
await student.goto(B + lessonHrefs[0]);
await submitIn(student, 'form[action*="/Complete"]');

S('Келісімсіз AI беттері: AI шақырылмайды, келісім панелі көрсетіледі');
await student.goto(B + '/Student/Ai');
await expectText(student, 'AI және деректеріңіз');
await shot(student, '01-ai-consent-panel');
check((await mock.stats()).requests === 0, 'Келісімге дейін provider-ге сұраныс жоқ');

S('Студент тестті қатемен тапсырады; нәтиже бетінде AI батырмасы');
const resultUrl = await takeTest(student, courseId, false);
const attemptId = resultUrl.split('/').pop();
await expectText(student, 'Қателерді AI арқылы талдау');
await shot(student, '02-test-result-ai-cta');

S('Келісімсіз талдау батырмасы → қате хабарлама, AI-ға дерек жіберілмейді');
await submitIn(student, '.ai-cta form');
check(student.url().includes(`/Student/Ai/Analysis/${attemptId}`), 'Талдау бетіне бағытталды');
check(await has(student, 'келісім'), 'Келісім талабы көрсетілді');
check((await mock.stats()).requests === 0, 'Келісімсіз provider-ге сұраныс жоқ');

S('Студент келісім береді');
await submitIn(student, 'form[action="/Student/Ai/Consent"]');
check(student.url().includes(`/Student/Ai/Analysis/${attemptId}`), 'Келісімнен кейін сол бетке қайтты');
check(!(await has(student, 'AI және деректеріңіз')), 'Келісім панелі жасырылды');

S('AI талдауы (mock provider): loading → нәтиже, AI белгісі, материал сілтемесі');
const analyzeBtn = student.locator('form[action*="/Student/Ai/Analyze"] button[type=submit]').first();
await Promise.all([student.waitForNavigation(), analyzeBtn.click()]);
await expectText(student, '[MOCK] Негізгі қателер');
check(await has(student, 'AI жасаған мазмұн'), 'AI жасаған мазмұн белгісі бар');
const materialLinks = await student.locator('.mistake-card a[href*="/Student/Learning/Resource/"]').evaluateAll(as => as.map(a => a.getAttribute('href')));
check(materialLinks.length > 0 && materialLinks.every(h => /\/Student\/Learning\/Resource\/\d+$/.test(h)), 'Материал сілтемелерін сервер құрды');
check(!(await has(student, 'Resource/999999')), 'Ойдан шыққан resourceId (999999) көрсетілмеді');
await shot(student, '03-ai-error-analysis', true);
const s1 = await mock.stats();
check(s1.byFeature.qadam_error_analysis === 1, 'Талдау үшін бір provider сұранысы');

S('Талдау бетін қайта ашу және қайта басу — кэш, жаңа сұраныс жоқ');
await student.reload();
await student.goto(resultUrl);
await submitIn(student, '.ai-cta form');
check(await has(student, 'Бұрынғы AI талдауы'), 'Кэш хабарламасы көрсетілді');
check((await mock.stats()).requests === s1.requests, 'Кэш: provider шақырылмады');

S('Материал сілтемесі нақты сабақты ашады');
await student.goto(B + materialLinks[0]);
check(/\/Student\/Learning\/Resource\/\d+$/.test(student.url()) && !(await has(student, 'Қате 404')), 'Ұсынылған сабақ ашылды');

S('Барлығы дұрыс тест: AI батырмасы жоқ, «Қате жауаптар жоқ»');
await takeTest(student, courseId, true);
check(await has(student, 'Қате жауаптар жоқ'), 'Қатесіз күй көрсетілді');
check(!(await student.locator('.ai-cta form').count()), 'AI батырмасы жоқ');

S('Dashboard: AI блогы, жүйелік ұсыным; бет ашылғанда AI шақырылмайды');
const before = (await mock.stats()).requests;
await student.goto(B + '/Student');
await expectText(student, 'AI көмекші');
check(await has(student, 'Әлсіз тақырыптар'), 'Әлсіз тақырыптар блогы');
check(await has(student, 'Соңғы AI талдауы'), 'Соңғы AI талдауы сілтемесі');
await shot(student, '04-dashboard-ai-section', true);
await student.goto(B + '/Student/Ai/Recommendations');
check(await has(student, 'Жүйелік ұсыным'), 'AI-ға дейін жүйелік ұсыным көрсетілді');
await shot(student, '05-recommendations-system-fallback');
check((await mock.stats()).requests === before, 'Dashboard/ұсыныстар беті AI шақырмады');

S('AI ұсыныстарын алу: тек сервер берген кандидаттар');
await submitIn(student, 'form[action="/Student/Ai/GenerateRecommendations"]');
const cards = await student.locator('.rec-card').count();
check(cards >= 1 && cards <= 5, `AI ұсыныс карталары: ${cards}`);
check(await has(student, 'AI ұсынымы'), 'AI ұсынымы белгісі');
check(!(await has(student, 'ойдан шыққан')), 'Ойдан шыққан ұсыныс көрсетілмеді');
await shot(student, '06-ai-recommendations', true);

S('Ұсынысты ашу → сабақ беті; ұсынысты жабу');
await Promise.all([student.waitForNavigation(), student.locator('.rec-card form[action*="OpenRecommendation"] button').first().click()]);
check(student.url().includes('/Student/Learning/Resource/'), 'Ұсыныс сабақты ашты');
await student.goto(B + '/Student/Ai/Recommendations');
check(await has(student, 'Ашылды'), 'Ұсыныс күйі: Ашылды');
const cardsBefore = await student.locator('.rec-card').count();
await Promise.all([student.waitForNavigation(), student.locator('.rec-card form[action*="DismissRecommendation"] button').last().click()]);
check((await student.locator('.rec-card').count()) === cardsBefore - 1, 'Ұсыныс жабылды');

S('AI Tutor: ұсынылған сұрақ → жауап, код блогы, көшіру батырмалары');
await student.goto(B + '/Student/Tutor');
await student.locator('[data-suggest]').first().click();
check((await student.inputValue('#tutor-message')).length > 10, 'Ұсынылған сұрақ енгізу өрісіне қойылды');
await Promise.all([student.waitForNavigation({ timeout: 60000 }), student.locator('#tutor-form button[type=submit]').click()]);
await expectText(student, '[MOCK] Сұрағыңыз');
check(await student.locator('.msg.assistant pre').count() > 0, 'Код блогы көрсетілді');
await student.locator('[data-copy-code]').first().click();
await student.waitForTimeout(300);
check(await has(student, 'Көшірілді'), 'Кодты көшіру батырмасы жұмыс істейді');
check((await student.locator('.msg.assistant strong').count()) > 0 && !(await student.locator('.msg.assistant').first().innerText()).includes('**'), '**қалың** мәтін қауіпсіз көрсетілді');
check(!(await student.locator('[data-ai-stop]').isVisible()), '«Тоқтату» батырмасы күту кезінде ғана көрінеді');
const clip = await student.evaluate(() => navigator.clipboard.readText());
check(clip.includes('for i in range(3)'), 'Clipboard-та код бар');
await shot(student, '07-ai-tutor-answer', true);

S('Tutor: екінші хабарлама (Ctrl+Enter), тарих сақталады, атау өзгертіледі');
await student.fill('#tutor-message', 'Ал while циклін қашан қолданған дұрыс?');
await Promise.all([student.waitForNavigation({ timeout: 60000 }), student.press('#tutor-message', 'Control+Enter')]);
check((await student.locator('.msg.user').count()) === 2, 'Екі студент хабарламасы');
await student.fill('#conv-title', 'Циклдер туралы');
await submitIn(student, 'form[action*="/Student/Tutor/Rename"]');
check(await has(student, 'Циклдер туралы'), 'Сұхбат атауы өзгерді');
const convUrl = student.url();

S('Tutor: XSS әрекеті мәтін ретінде көрсетіледі');
await student.fill('#tutor-message', `<img src=x onerror="alert(1)"><script>alert('xss')</script>`);
await Promise.all([student.waitForNavigation({ timeout: 60000 }), student.locator('#tutor-form button[type=submit]').click()]);
check((await student.locator('.msg img[src="x"], .msg script').count()) === 0, 'Инъекцияланған HTML элемент жоқ');
check(await has(student, '&lt;script&gt;'), 'Мәтін encode етілді');

S('Tutor: «Тоқтату» батырмасы, содан кейін «Қайта жіберу»');
await mock.mode('slow');
await student.fill('#tutor-message', 'Рекурсия дегеніміз не?');
await student.locator('#tutor-form button[type=submit]').click();
await student.locator('[data-ai-stop]').waitFor({ state: 'visible' });
await shot(student, '08-ai-tutor-loading-stop');
await student.locator('[data-ai-stop]').click();
await student.locator('.notice.error', { hasText: 'тоқтатылды' }).waitFor();
await student.waitForLoadState('load'); await student.waitForTimeout(1800);
await mock.mode('normal');
await student.goto(convUrl);
const retry = student.locator('form[action*="/Student/Tutor/Retry"]');
check(await retry.count() === 1, '«Қайта жіберу» батырмасы көрсетілді');
await Promise.all([student.waitForNavigation(), retry.locator('button').click()]);
check(await has(student, 'Сұрағыңыз: Рекурсия дегеніміз не?'), 'Қайта жіберілген хабарламаға жауап келді');

S('Оқу жоспары: 30 мин/күн → 7 күн, уақыт шектен аспайды');
await student.goto(`${B}/Student/Ai/StudyPlan?courseId=${courseId}`);
await student.check('input[name=minutesPerDay][value="30"]');
await submitIn(student, 'form[action="/Student/Ai/CreateStudyPlan"]');
check((await student.locator('.plan-day').count()) === 7, 'Жоспарда 7 күн');
const minutes = await student.locator('.plan-day').evaluateAll(ds => ds.map(d => Number((d.textContent.match(/(\d+)\s*мин/) ?? [0, 0])[1])));
check(minutes.every(m => m > 0 && m <= 30), `Күндік уақыт ≤ 30 мин (${minutes.join(',')})`);
await shot(student, '09-ai-study-plan', true);

// ================= Student 2: IDOR, provider error, fallback =================
const student2 = await newPage();
S('Екінші студент бөтен талдау мен сұхбатты аша алмайды (404)');
await register(student2, 'Ерлан Сәкенұлы', student2Email);
const idor1 = await student2.goto(`${B}/Student/Ai/Analysis/${attemptId}`);
check(idor1.status() === 404, `Бөтен талдау: ${idor1.status()}`);
const idor2 = await student2.goto(convUrl);
check(idor2.status() === 404, `Бөтен сұхбат: ${idor2.status()}`);

S('Provider қатесі (503 + retry): түсінікті қате және жүйелік ұсыным');
await enroll(student2);
await student2.goto(B + '/Student/Ai/Recommendations');
await submitIn(student2, 'form[action="/Student/Ai/Consent"]');
await mock.mode('fail503');
const failBefore = (await mock.stats()).requests;
await submitIn(student2, 'form[action="/Student/Ai/GenerateRecommendations"]');
await mock.mode('normal');
check(await has(student2, 'уақытша қолжетімсіз'), 'Қауіпсіз қате хабарламасы');
check(await has(student2, 'Жүйелік ұсыным'), 'Fallback: жүйелік ұсыным көрсетілді');
check(!(await has(student2, 'Service Unavailable')), 'Provider-дің ішкі қате мәтіні көрсетілмеді');
check((await mock.stats()).requests - failBefore === 3, 'Retry: 1 + 2 қайталау');
await shot(student2, '10-ai-provider-error-fallback');

// ================= Teacher & Admin =================
S('Оқытушы: «Оқу қиындықтары» (DB агрегаты, AI емес)');
await teacher.goto(B + '/Teacher');
await expectText(teacher, 'Оқу қиындықтары');
check(!(await has(teacher, '[MOCK]')), 'Оқытушыға студенттің AI мазмұны көрсетілмейді');
await shot(teacher, '11-teacher-learning-difficulties', true);

S('Admin: AI мониторинг, кілт көрсетілмейді, provider тексерісі');
await admin.goto(B + '/Admin/Ai');
await expectText(admin, 'AI мониторинг');
check(!(await has(admin, MOCK_KEY)), 'API кілті көрсетілмейді');
check(!(await has(admin, '[MOCK]')), 'Студенттердің AI мазмұны көрсетілмейді');
await submitIn(admin, 'form[action="/Admin/Ai/Check"]');
check(await has(admin, 'Provider жауап берді'), 'Health check сәтті');
await shot(admin, '12-admin-ai-monitoring', true);

// ================= Mobile + dark =================
S('Mobile 390px dark: Tutor, талдау, ұсыныстар, жоспар — overflow жоқ');
const mobile = await newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
await login(mobile, studentEmail, PASS);
await mobile.evaluate(() => localStorage.setItem('qadam-theme', 'dark'));
for (const [path, name] of [[convUrl.replace(B, ''), '13-mobile-dark-tutor'], [`/Student/Ai/Analysis/${attemptId}`, '14-mobile-dark-analysis'], ['/Student/Ai/Recommendations', '15-mobile-dark-recommendations'], [`/Student/Ai/StudyPlan?courseId=${courseId}`, '16-mobile-dark-study-plan']]) {
  await mobile.goto(B + path);
  const o = await overflow(mobile); log(`   ${path} overflow =`, o);
  check(o <= 2, `mobile overflow ${path} = ${o}px`);
  await shot(mobile, name);
}

S('Desktop light: AI hub беті');
await student.goto(B + '/Student/Ai');
await shot(student, '17-ai-hub');

S('Келісімді қайтару: AI әрекеттері қайта бұғатталады');
await submitIn(student, 'form[action="/Student/Ai/Consent"]');
await student.goto(convUrl);
check(await student.locator('#tutor-message[disabled]').count() === 1, 'Келісімсіз Tutor енгізуі өшірулі');

S('Сұхбатты өшіру (растаумен)');
await student.goto(B + '/Student/Ai');
await submitIn(student, 'form[action="/Student/Ai/Consent"]');
await student.goto(convUrl);
await submitIn(student, 'form[action*="/Student/Tutor/Delete"]');
const gone = await student.goto(convUrl);
check(gone.status() === 404, 'Өшірілген сұхбат 404');

S('Mock provider бақылауы: кілт дұрыс, PII жоқ, system prompt бірінші');
const st = await mock.stats();
log('   mock stats:', JSON.stringify({ requests: st.requests, byFeature: st.byFeature, unauthorized: st.unauthorized, pii: st.piiViolations.length, model: st.lastModel }));
check(st.unauthorized === 0, 'Bearer кілті дұрыс жіберілді');
check(st.piiViolations.length === 0, `AI-ға email жіберілмеді (${st.piiViolations.join('; ')})`);
check(st.systemPromptsOk, 'Әр сұраныста system prompt бірінші');
check(st.maxCompletionTokens.every(t => t > 0 && t <= 2500), 'max_completion_tokens шектелген');

await browser.close();
console.log('\n' + checks.join('\n'));
log('ERR_ABORTED (навигация/тоқтату кезінде, ақпарат үшін):', aborted.length);
log('PROBLEMS:', problems.length ? '\n' + problems.join('\n') : 'жоқ');
log(`E2E ${problems.length ? 'FAILED' : 'OK'} — қадамдар:`, step, '· тексерістер:', checks.length);
process.exit(problems.length ? 1 : 0);
