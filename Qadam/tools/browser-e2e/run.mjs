// Qadam Phase 01 — нақты браузердегі E2E сценарий (Playwright-core + жүйелік Chrome).
import { chromium } from 'playwright-core';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const B = process.env.QADAM_BASE_URL ?? 'http://localhost:5299';
const ADMIN_EMAIL = process.env.QADAM_E2E_ADMIN_EMAIL, ADMIN_PASSWORD = process.env.QADAM_E2E_ADMIN_PASSWORD;
if (!ADMIN_EMAIL || !ADMIN_PASSWORD) { console.error('QADAM_E2E_ADMIN_EMAIL және QADAM_E2E_ADMIN_PASSWORD орнатыңыз (Bootstrap admin).'); process.exit(2); }
const SHOTS = (process.env.QADAM_SHOTS_DIR ?? path.join(os.tmpdir(), 'qadam-e2e', 'shots')).replace(/[/]?$/, '/');
fs.mkdirSync(SHOTS, { recursive: true });
const stamp = Date.now().toString().slice(-6);
const teacherEmail = `e2e.teacher.${stamp}@qadam.local`;
const studentEmail = `e2e.student.${stamp}@qadam.local`;
const PASS = 'E2eStrong2026A';
const courseTitle = `E2E курс ${stamp}`;
const log = (...a) => console.log(new Date().toISOString().slice(11, 19), ...a);
const problems = [];

const browser = await chromium.launch({ channel: 'chrome', headless: true });

async function newPage(opts = {}) {
  const ctx = await browser.newContext({ viewport: { width: 1366, height: 900 }, locale: 'kk-KZ', ...opts });
  const page = await ctx.newPage();
  page.on('dialog', d => d.accept());
  page.on('pageerror', e => problems.push(`JS error ${page.url()}: ${e.message}`));
  page.on('console', m => { if (m.type() === 'error') problems.push(`console ${page.url()}: ${m.text()}`); });
  page.on('response', r => { if (r.status() >= 500) problems.push(`HTTP ${r.status()} ${r.url()}`); });
  return page;
}
async function shot(page, name) { await page.screenshot({ path: SHOTS + name + '.png', fullPage: false }); }
async function expectText(page, text) {
  if (!(await page.content()).includes(text)) throw new Error(`"${text}" табылмады: ${page.url()}`);
}
async function login(page, email, password) {
  await page.goto(B + '/Account/Login');
  await page.fill('#Email', email); await page.fill('#Password', password);
  await Promise.all([page.waitForLoadState('load'), page.click('button.auth-submit')]);
}
async function logout(page) {
  const btn = page.locator('form[action="/Account/Logout"] button').first();
  await Promise.all([page.waitForNavigation(), btn.click()]);
}
// Растау қажет формалар (data-confirm) сайттың өз модаль терезесі арқылы расталады.
const submitIn = async (page, formSel) => {
  const form = page.locator(formSel).first();
  if ((await form.getAttribute('data-confirm')) === null)
    return Promise.all([page.waitForNavigation(), form.locator('button[type=submit]').first().click()]);
  await form.locator('button[type=submit]').first().click();
  return Promise.all([page.waitForNavigation(), page.locator('dialog.modal[open] [data-confirm-ok]').click()]);
};

let step = 0; const S = (m) => log(`${String(++step).padStart(2, '0')}.`, m);

// ---------- Admin ----------
const admin = await newPage();
S('Admin кіреді'); await login(admin, ADMIN_EMAIL, ADMIN_PASSWORD);
if (!admin.url().endsWith('/Admin')) throw new Error('Admin dashboard-қа бармады: ' + admin.url());
await shot(admin, '01-admin-dashboard');
S('Admin teacher құрады');
await admin.goto(B + '/Admin/Users/CreateTeacher');
await admin.fill('#FullName', 'E2E Оқытушы'); await admin.fill('#Email', teacherEmail); await admin.fill('#Password', PASS);
await submitIn(admin, 'form[action$="CreateTeacher"]');
await expectText(admin, teacherEmail);
await shot(admin, '02-admin-users');
S('Admin шығады (POST logout)'); await logout(admin);

// ---------- Teacher ----------
const teacher = await newPage();
S('Teacher кіреді'); await login(teacher, teacherEmail, PASS);
if (!teacher.url().endsWith('/Teacher')) throw new Error('Teacher dashboard-қа бармады: ' + teacher.url());
S('Teacher курс құрады (draft)');
await teacher.goto(B + '/Teacher/Courses/Create');
await teacher.fill('#Title', courseTitle);
await teacher.fill('#ShortDescription', 'Браузер арқылы тексерілетін курс');
await teacher.fill('#Description', 'Бұл курс Phase 01 E2E сценарийі үшін құрылды.');
await teacher.selectOption('#CategoryId', { index: 1 });
await submitIn(teacher, 'form.form-panel');
await teacher.goto(B + '/Teacher/Courses');
const row = teacher.locator('tr, article, .card').filter({ hasText: courseTitle }).first();
const manageHref = await row.locator('a[href*="/Teacher/Content/Manage"]').first().getAttribute('href');
const courseId = Number(new URL(B + manageHref).searchParams.get('courseId'));
log('   courseId =', courseId);
await shot(teacher, '03-teacher-courses');

S('Teacher тақырып қосады');
await teacher.goto(B + manageHref);
await teacher.locator('form[action$="AddTopic"] [name=Title]').fill('Кіріспе тақырып');
await submitIn(teacher, 'form[action$="AddTopic"]');
S('Teacher сабақ қосады');
await teacher.locator('summary', { hasText: 'Материал қосу' }).first().click();
await teacher.locator('form[action$="AddResource"] [name=Title]').fill('Алғашқы сабақ');
await teacher.locator('form[action$="AddResource"] [name=Content]').fill('## Түсіндірме\nБұл E2E сабағы.\n- бірінші пункт\n- екінші пункт');
await submitIn(teacher, 'form[action$="AddResource"]');
S('Teacher тақырып пен сабақты жариялайды');
for (const sel of ['form[action$="SetTopicStatus"]', 'form[action$="SetResourceStatus"]']) {
  const f = teacher.locator(sel).filter({ hasText: 'Жариялау' }).first();
  if (await f.count()) await Promise.all([teacher.waitForNavigation(), f.locator('button').click()]);
}
await shot(teacher, '04-teacher-content');

S('Teacher тест құрады');
await teacher.goto(`${B}/Teacher/Tests?courseId=${courseId}`);
await teacher.locator('form[action$="/Create"] [name=Title]').fill('E2E тест');
await teacher.locator('form[action$="/Create"] [name=PassingPercentage]').fill('50');
await teacher.locator('form[action$="/Create"] [name=TimeLimitMinutes]').fill('10');
await submitIn(teacher, 'form[action$="/Create"]');
if (!teacher.url().includes('/Tests/Manage')) {
  const href = await teacher.locator('a[href*="/Teacher/Tests/Manage"]').first().getAttribute('href');
  await teacher.goto(B + href);
}
S('Teacher сұрақтар қосады (single-choice + true/false)');
await teacher.fill('#Text', '2 + 2 нешеге тең?');
await teacher.fill('[name="Options[0]"]', '3'); await teacher.fill('[name="Options[1]"]', '4');
await teacher.check('input[name=CorrectOptionIndex][value="1"]');
await submitIn(teacher, 'form[action$="AddQuestion"]');
await teacher.fill('#Text', 'HTML — бағдарламалау тілі емес, белгілеу тілі.');
await teacher.selectOption('#Type', 'TrueFalse');
await teacher.check('input[name=TrueFalseAnswer][value="true"]');
await submitIn(teacher, 'form[action$="AddQuestion"]');
S('Teacher тестті жариялайды');
await submitIn(teacher, 'form[action$="/Publish"]');
await shot(teacher, '05-teacher-test-manage');

S('Teacher тапсырма құрады және жариялайды');
await teacher.goto(`${B}/Teacher/Assignments?courseId=${courseId}`);
await teacher.locator('form[action$="/Create"] [name=Title]').fill('E2E тапсырма');
await teacher.locator('form[action$="/Create"] [name=Description]').fill('Екі санның қосындысын шығаратын бағдарлама жазыңыз.');
await teacher.locator('form[action$="/Create"] [name=MaxScore]').fill('10');
await teacher.locator('form[action$="/Create"] input[type=checkbox][name=Publish]').check();
await submitIn(teacher, 'form[action$="/Create"]');
S('Teacher курсты жариялайды');
await teacher.goto(B + '/Teacher/Courses');
const pub = teacher.locator('tr, article, .card').filter({ hasText: courseTitle }).first().locator('form[action$="/Publish"] button');
await Promise.all([teacher.waitForNavigation(), pub.click()]);
await expectText(teacher, 'жарияланды');

// ---------- Student (mobile viewport + dark theme) ----------
const student = await newPage();
S('Student тіркеледі');
await student.goto(B + '/Account/Register');
await student.fill('#FullName', 'E2E Студент'); await student.fill('#Email', studentEmail);
await student.fill('#Password', PASS); await student.fill('#ConfirmPassword', PASS);
await Promise.all([student.waitForNavigation(), student.click('button.auth-submit')]);
if (!student.url().endsWith('/Student')) throw new Error('Student dashboard-қа бармады: ' + student.url());
await shot(student, '06-student-dashboard-empty');
S('Student каталогтан курсты іздейді');
await student.goto(`${B}/Courses?search=${encodeURIComponent('E2E курс')}`);
await expectText(student, courseTitle);
await shot(student, '07-catalog-search');
S('Student курсқа тіркеледі');
await student.locator('article.course-card', { hasText: courseTitle }).locator('a.text-link').click(); await student.waitForLoadState();
await Promise.all([student.waitForNavigation(), student.locator('form[action="/Courses/Enroll"] button').click()]);
S('Student сабақты ашады');
await student.locator('a[href*="/Student/Learning/Resource/"]').first().click(); await student.waitForLoadState();
await expectText(student, 'бірінші пункт');
await shot(student, '08-lesson-viewer');
S('Student сабақты аяқтайды');
await submitIn(student, 'form[action*="/Complete"]');
S('Student тестті бастайды');
await student.goto(`${B}/Student/Learning/Course/${courseId}`);
await expectText(student, '100');
await Promise.all([student.waitForNavigation(), student.locator('form[action*="/Student/Tests/Start"] button').first().click()]);
await shot(student, '09-test-take');
S('Student жауап береді және тапсырады');
const radios = student.locator('input[type=radio][name^="answers["]');
// Бірінші сұрақ: "4"; екінші: "Дұрыс"
await student.locator('label', { hasText: /^\s*4\s*$/ }).locator('input').check().catch(() => radios.nth(1).check());
await student.locator('label', { hasText: 'Дұрыс' }).locator('input').first().check();
await submitIn(student, 'form[action*="/Student/Tests/Submit"]');
await expectText(student, '100');
await shot(student, '10-test-result');
S('AI өшірулі: нәтиже, dashboard, AI беттері — бірыңғай «AI жұмыс істеп тұрған жоқ» хабарламасы, жалған AI жоқ');
const AI_OFF = 'Кешірім өтінеміз, жасанды интеллект (AI) қазір жұмыс істеп тұрған жоқ.';
await expectText(student, 'Жауаптар мен түсіндірмелер'); await expectText(student, 'Қате жауаптар жоқ.'); // барлығы дұрыс — AI қажет емес
for (const path of ['/Student', '/Student/Ai', '/Student/Ai/Recommendations', '/Student/Ai/StudyPlan', '/Student/Tutor']) {
  const r = await student.goto(B + path);
  if (r.status() !== 200) problems.push(`AI өшірулі: ${path} HTTP ${r.status()}`);
  await expectText(student, AI_OFF);
  await expectText(student, 'AI қызметі уақытша қолжетімсіз. Платформаның қалған мүмкіндіктерін пайдалана аласыз.');
  if (await student.locator('.ai-label').count()) problems.push(`AI өшірулі: ${path} бетінде AI мазмұны көрсетілді`);
}
if ((await student.locator('#tutor-message[disabled]').count()) !== 1) problems.push('AI өшірулі: Tutor хабарлама өрісі бұғатталмаған');
if ((await student.locator('#tutor-form button[type=submit][disabled]').count()) !== 1) problems.push('AI өшірулі: Tutor «Жіберу» батырмасы бұғатталмаған');
await shot(student, '10b-ai-unavailable');
S('Student тапсырма жібереді (код орындалмайды)');
await student.goto(`${B}/Student/Assignments`);
await student.locator('a[href*="/Student/Assignments/Details/"]').filter({ hasText: /./ }).first().click(); await student.waitForLoadState();
await student.fill('[name=TextAnswer]', 'Шешім: екі санды оқып, қосындысын шығарамын.');
await student.fill('[name=CodeAnswer]', '<script>alert("xss")</script>\nprint(int(input()) + int(input()))');
await submitIn(student, 'form[action*="/Student/Assignments/Submit"]');
await shot(student, '11-assignment-submitted');

S('Teacher жауапты бағалайды');
await teacher.goto(`${B}/Teacher/Assignments?courseId=${courseId}`);
await teacher.locator('a[href*="/Teacher/Assignments/Submissions/"]').first().click(); await teacher.waitForLoadState();
await expectText(teacher, '&lt;script&gt;'); // XSS payload мәтін ретінде көрсетілді
await teacher.fill('[name=Score]', '9'); await teacher.fill('[name=Feedback]', 'Жақсы шешім.');
await submitIn(teacher, 'form[action$="/Grade"]');
await shot(teacher, '12-teacher-grading');
S('Student бағаны және dashboard прогресін көреді');
await student.goto(`${B}/Student/Assignments`); await expectText(student, '9');
await student.goto(B + '/Student'); await expectText(student, courseTitle);
await shot(student, '13-student-dashboard');
S('Teacher dashboard нақты деректерді көрсетеді');
await teacher.goto(B + '/Teacher'); await shot(teacher, '14-teacher-dashboard');
S('Бес міндетті есеп және CSV экспорт жұмыс істейді');
for (const [action, title] of [['Index', 'Курстар бойынша'], ['Progress', 'Курс прогресі'], ['Tests', 'Тест нәтижелері'], ['Activity', 'Белсенділік'], ['Xp', 'XP']]) {
  const r = await teacher.goto(`${B}/Teacher/Reports/${action}?CourseId=${courseId}`);
  if (r.status() !== 200) problems.push(`Есеп ${action}: HTTP ${r.status()}`);
  await expectText(teacher, title);
  if (action !== 'Index') {
    const csv = await teacher.request.get(`${B}/Teacher/Reports/${action}?CourseId=${courseId}&format=csv`);
    if (csv.status() !== 200 || !(csv.headers()['content-type'] ?? '').includes('csv')) problems.push(`CSV ${action}: HTTP ${csv.status()}`);
  }
}
await shot(teacher, '14b-teacher-report');
S('Student Teacher аймағына кіре алмайды');
await student.goto(B + '/Teacher'); if (!student.url().includes('AccessDenied')) throw new Error('Student Teacher аймағына кірді!');

// ---------- Responsive + dark theme ----------
S('Mobile (390px) және dark theme тексерісі');
const mobile = await newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
await mobile.goto(B + '/');
await shot(mobile, '15-mobile-home-light');
const toggle = mobile.locator('.menu-toggle, #menuToggle, [aria-controls]').first();
if (await toggle.count()) { await toggle.click(); await mobile.waitForTimeout(200); log('   menu aria-expanded =', await toggle.getAttribute('aria-expanded')); await shot(mobile, '16-mobile-menu-open'); }
await mobile.evaluate(() => localStorage.setItem('qadam-theme', 'dark'));
await mobile.goto(B + '/Courses');
const dark = await mobile.evaluate(() => document.documentElement.dataset.theme === 'dark');
log('   dark class =', dark);
await shot(mobile, '17-mobile-catalog-dark');
const overflow = await mobile.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
log('   horizontal overflow px =', overflow);
if (!dark) problems.push('Dark theme қолданылмады');
S('Тақырып сақталады: басқа бетке өткенде және toggle-дан кейін қайта жүктегенде');
await mobile.goto(B + '/Home/Games');
if ((await mobile.evaluate(() => document.documentElement.dataset.theme)) !== 'dark') problems.push('Dark тақырып басқа бетте сақталмады');
await mobile.locator('[data-theme-toggle]').first().click();
await mobile.reload();
if ((await mobile.evaluate(() => document.documentElement.dataset.theme)) !== 'light') problems.push('Тақырып ауыстыру қайта жүктегенде сақталмады');
await mobile.locator('[data-theme-toggle]').first().click();
await mobile.goto(B + '/Courses');
if (overflow > 2) problems.push(`Mobile horizontal overflow ${overflow}px on /Courses`);
await student.evaluate(() => localStorage.setItem('qadam-theme', 'dark'));
await student.goto(B + '/Student'); await shot(student, '18-student-dashboard-dark');

S('Student шығады'); await logout(student);
await browser.close();
log('PROBLEMS:', problems.length ? '\n' + problems.join('\n') : 'жоқ');
log('E2E OK — қадамдар:', step);
