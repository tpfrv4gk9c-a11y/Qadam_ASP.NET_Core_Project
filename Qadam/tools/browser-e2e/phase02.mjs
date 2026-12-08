// Qadam Phase 02 — Gamification & Analytics: нақты браузердегі E2E сценарий (Playwright-core + жүйелік Chrome).
// Қосымшаны оқшауланған (уақытша) базамен іске қосыңыз — README.md, «Тесттер» бөлімі. Credentials тек environment variables арқылы.
import { chromium } from 'playwright-core';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const B = process.env.QADAM_BASE_URL ?? 'http://localhost:5299';
const ADMIN_EMAIL = process.env.QADAM_E2E_ADMIN_EMAIL, ADMIN_PASSWORD = process.env.QADAM_E2E_ADMIN_PASSWORD;
if (!ADMIN_EMAIL || !ADMIN_PASSWORD) { console.error('QADAM_E2E_ADMIN_EMAIL және QADAM_E2E_ADMIN_PASSWORD орнатыңыз (Bootstrap admin).'); process.exit(2); }
const SHOTS = (process.env.QADAM_SHOTS_DIR ?? path.join(os.tmpdir(), 'qadam-e2e', 'shots-phase02')).replace(/[/]?$/, '/');
fs.mkdirSync(SHOTS, { recursive: true });
const stamp = Date.now().toString().slice(-6);
const PASS = 'E2eStrong2026A';
const teacherEmail = `p2.teacher.${stamp}@qadam.local`;
const teacherBEmail = `p2.teacherb.${stamp}@qadam.local`;
const studentEmail = `p2.student.${stamp}@qadam.local`;
const student2Email = `p2.student2.${stamp}@qadam.local`;
const courseTitle = `Gamification курсы ${stamp}`;
const log = (...a) => console.log(new Date().toISOString().slice(11, 19), ...a);
const problems = [];
const checks = [];
const aborted = []; // скрипт бетті тез ауыстырғанда Chrome тоқтатқан сұраныстар (сервер қатесі емес) — бөлек есептеледі
const check = (ok, message) => { checks.push(`${ok ? 'OK  ' : 'FAIL'} ${message}`); if (!ok) problems.push('Тексеріс сәтсіз: ' + message); };

const browser = await chromium.launch({ channel: 'chrome', headless: true });

async function newPage(opts = {}) {
  const ctx = await browser.newContext({ viewport: { width: 1366, height: 900 }, locale: 'kk-KZ', ...opts });
  const page = await ctx.newPage();
  page.on('dialog', d => d.accept());
  page.on('pageerror', e => problems.push(`JS error ${page.url()}: ${e.message}`));
  page.on('console', m => { if (m.type() === 'error') problems.push(`console ${page.url()}: ${m.text()}`); });
  page.on('requestfailed', r => (r.failure()?.errorText === 'net::ERR_ABORTED' ? aborted : problems).push(`network ${r.failure()?.errorText} ${r.url()}`));
  page.on('response', r => { if (r.status() >= 500) problems.push(`HTTP ${r.status()} ${r.url()}`); });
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
async function logout(page) {
  const btn = page.locator('form[action="/Account/Logout"] button').first();
  await Promise.all([page.waitForNavigation(), btn.click()]);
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
/** Dashboard level card-тағы жалпы XP (сервер есептеген мән). */
async function totalXp(page) {
  await page.goto(B + '/Student');
  const text = await page.locator('.level-card b.big').first().innerText();
  return Number(text.replace(/[^0-9]/g, ''));
}
async function createTeacher(admin, name, email) {
  await admin.goto(B + '/Admin/Users/CreateTeacher');
  await admin.fill('#FullName', name); await admin.fill('#Email', email); await admin.fill('#Password', PASS);
  await submitIn(admin, 'form[action$="CreateTeacher"]');
}
async function takeTest(page, courseId, pass) {
  await page.goto(`${B}/Student/Learning/Course/${courseId}`);
  await Promise.all([page.waitForNavigation(), page.locator('form[action*="/Student/Tests/Start"] button').first().click()]);
  await page.locator('label', { hasText: pass ? /^\s*4\s*$/ : /^\s*3\s*$/ }).locator('input').check();
  await page.locator('label', { hasText: pass ? 'Дұрыс' : 'Жалған' }).locator('input').first().check();
  await submitIn(page, 'form[action*="/Student/Tests/Submit"]');
}
// Мобильді viewport-та контент кең болса Chrome беттің layout ені (innerWidth) өзін ұлғайтады, сондықтан нақты 390px-пен салыстырамыз.
async function overflow(page, width = 390) { return page.evaluate(w => Math.max(document.documentElement.scrollWidth, window.innerWidth) - w, width); }

let step = 0; const S = (m) => log(`${String(++step).padStart(2, '0')}.`, m);

// ================= Admin =================
const admin = await newPage();
S('Admin кіреді және екі оқытушы құрады');
await login(admin, ADMIN_EMAIL, ADMIN_PASSWORD);
check(admin.url().endsWith('/Admin'), 'Admin dashboard ашылды');
await createTeacher(admin, 'Gamification Оқытушы', teacherEmail);
await createTeacher(admin, 'Басқа Оқытушы', teacherBEmail);
await expectText(admin, teacherBEmail);

// ================= Teacher A: курс =================
const teacher = await newPage();
S('Teacher A курс, тақырып, 2 міндетті материал құрады');
await login(teacher, teacherEmail, PASS);
await teacher.goto(B + '/Teacher/Courses/Create');
await teacher.fill('#Title', courseTitle);
await teacher.fill('#ShortDescription', 'XP, деңгей және есептерді тексеретін курс');
await teacher.fill('#Description', 'Phase 02 E2E сценарийі үшін құрылған курс.');
await teacher.selectOption('#CategoryId', { index: 1 });
await submitIn(teacher, 'form.form-panel');
await teacher.goto(B + '/Teacher/Courses');
const manageHref = await teacher.locator('tr, article, .card').filter({ hasText: courseTitle }).first().locator('a[href*="/Teacher/Content/Manage"]').first().getAttribute('href');
const courseId = Number(new URL(B + manageHref).searchParams.get('courseId'));
log('   courseId =', courseId);
await teacher.goto(B + manageHref);
await teacher.locator('form[action$="AddTopic"] [name=Title]').fill('Негіздер');
await submitIn(teacher, 'form[action$="AddTopic"]');
for (const [title, body] of [['Бірінші сабақ', 'Айнымалылар туралы.\n- бірінші пункт'], ['Екінші сабақ', 'Шарттар туралы.\n- екінші пункт']]) {
  await teacher.locator('summary', { hasText: 'Материал қосу' }).first().click();
  await teacher.locator('form[action$="AddResource"] [name=Title]').fill(title);
  await teacher.locator('form[action$="AddResource"] [name=Content]').fill(body);
  await submitIn(teacher, 'form[action$="AddResource"]');
}
for (let i = 0; i < 4; i++) {
  const f = teacher.locator('form[action$="SetTopicStatus"], form[action$="SetResourceStatus"]').filter({ hasText: 'Жариялау' }).first();
  if (!(await f.count())) break;
  await Promise.all([teacher.waitForNavigation(), f.locator('button').click()]);
}

S('Teacher A тест (2 сұрақ, өту шегі 50%) және тапсырма құрады, курсты жариялайды');
await teacher.goto(`${B}/Teacher/Tests?courseId=${courseId}`);
await teacher.locator('form[action$="/Create"] [name=Title]').fill('Негіздер тесті');
await teacher.locator('form[action$="/Create"] [name=PassingPercentage]').fill('50');
await teacher.locator('form[action$="/Create"] [name=TimeLimitMinutes]').fill('10');
await submitIn(teacher, 'form[action$="/Create"]');
if (!teacher.url().includes('/Tests/Manage')) await teacher.goto(B + await teacher.locator('a[href*="/Teacher/Tests/Manage"]').first().getAttribute('href'));
await teacher.fill('#Text', '2 + 2 нешеге тең?');
await teacher.fill('[name="Options[0]"]', '3'); await teacher.fill('[name="Options[1]"]', '4');
await teacher.check('input[name=CorrectOptionIndex][value="1"]');
await submitIn(teacher, 'form[action$="AddQuestion"]');
await teacher.fill('#Text', 'HTML — белгілеу тілі.');
await teacher.selectOption('#Type', 'TrueFalse');
await teacher.check('input[name=TrueFalseAnswer][value="true"]');
await submitIn(teacher, 'form[action$="AddQuestion"]');
await submitIn(teacher, 'form[action$="/Publish"]');
await teacher.goto(`${B}/Teacher/Assignments?courseId=${courseId}`);
await teacher.locator('form[action$="/Create"] [name=Title]').fill('Практикалық тапсырма');
await teacher.locator('form[action$="/Create"] [name=Description]').fill('Екі санның қосындысын есептеңіз.');
await teacher.locator('form[action$="/Create"] [name=MaxScore]').fill('10');
await teacher.locator('form[action$="/Create"] input[type=checkbox][name=Publish]').check();
await submitIn(teacher, 'form[action$="/Create"]');
await teacher.goto(B + '/Teacher/Courses');
await Promise.all([teacher.waitForNavigation(), teacher.locator('tr, article, .card').filter({ hasText: courseTitle }).first().locator('form[action$="/Publish"] button').click()]);

// ================= Student 1 =================
const student = await newPage();
S('Student тіркеледі: Level 1, 0 XP (тіркелу/кіру XP бермейді)');
await register(student, 'Айгерім Нұрланқызы', studentEmail);
check(await totalXp(student) === 0, 'Жаңа студентте 0 XP');
await expectText(student, 'Деңгей 1');
await shot(student, '01-student-dashboard-level1');

S('Student курсқа тіркеледі — enrollment XP бермейді');
await student.goto(`${B}/Courses?search=${encodeURIComponent(courseTitle)}`);
await student.locator('article.course-card', { hasText: courseTitle }).locator('a.text-link').click(); await student.waitForLoadState();
await Promise.all([student.waitForNavigation(), student.locator('form[action="/Courses/Enroll"] button').click()]);
check(await totalXp(student) === 0, 'Enrollment-тан кейін 0 XP');

S('Сабақты ашу XP бермейді');
await student.goto(`${B}/Student/Learning/Course/${courseId}`);
const lessonHrefs = await student.locator('a[href*="/Student/Learning/Resource/"]').evaluateAll(as => [...new Set(as.map(a => a.getAttribute('href')))]);
await student.goto(B + lessonHrefs[0]);
await student.reload();
check(await totalXp(student) === 0, 'Сабақты ашу/қайта ашу XP бермейді');

S('Бірінші сабақты аяқтау: +10 XP және «Алғашқы қадам» хабарламасы');
await student.goto(B + lessonHrefs[0]);
await submitIn(student, 'form[action*="/Complete"]');
const toastShown = await student.locator('[data-toast]').filter({ hasText: 'Алғашқы қадам' }).count();
check(toastShown === 1, 'Жетістік хабарламасы көрсетілді');
await shot(student, '02-achievement-toast');
check(await totalXp(student) === 10, 'Материал аяқтау = 10 XP');

S('Бетті жаңарту хабарламаны қайталамайды');
await student.reload();
check((await student.locator('[data-toast]').filter({ hasText: 'Алғашқы қадам' }).count()) === 0, 'Хабарлама қайта көрсетілмеді');

S('Қайталанған «аяқтау» POST (double submit / retry) XP-ті қайталамайды');
await student.goto(B + lessonHrefs[0]);
const token = await student.locator('input[name=__RequestVerificationToken]').first().inputValue();
const resourceId = lessonHrefs[0].split('/').pop();
await Promise.all([1, 2, 3].map(() => student.request.post(B + '/Student/Learning/Complete', { form: { id: resourceId, __RequestVerificationToken: token }, maxRedirects: 0 })));
check(await totalXp(student) === 10, 'Параллель қайта POST-тан кейін де 10 XP');

S('Екінші сабақ: курс аяқталды (+10 +50)');
await student.goto(B + lessonHrefs[1]);
await submitIn(student, 'form[action*="/Complete"]');
check(await totalXp(student) === 70, 'Курс аяқтау: 70 XP');
await expectText(student, 'Аяқталған (1)');

S('Тесттен өтпеу XP бермейді');
await takeTest(student, courseId, false);
check(await totalXp(student) === 70, 'Өтпеген тест XP бермейді');

S('Тесттен алғаш өту: +30 XP → 100 XP, Level 2 хабарламасы');
await takeTest(student, courseId, true); // нәтиже беті — хабарлама осында бір рет шығады
check((await student.locator('[data-toast]').filter({ hasText: 'Жаңа деңгей: 2' }).count()) === 1, 'Level-up хабарламасы');
await shot(student, '03-level-up-toast');
check(await totalXp(student) === 100, 'Тест: 100 XP');
await expectText(student, 'Деңгей 2');

S('Тесттен қайта өту XP бермейді');
await takeTest(student, courseId, true);
check(await totalXp(student) === 100, 'Қайта өту: әлі 100 XP');

S('Тапсырманы жіберу XP бермейді');
await student.goto(`${B}/Student/Assignments`);
await student.locator('a[href*="/Student/Assignments/Details/"]').first().click(); await student.waitForLoadState();
const assignmentUrl = student.url();
await student.fill('[name=TextAnswer]', 'Бірінші нұсқа');
await submitIn(student, 'form[action*="/Student/Assignments/Submit"]');
check(await totalXp(student) === 100, 'Жіберу XP бермейді');

S('Teacher 5/10 + қайта тапсыру сұрайды → XP жоқ');
await teacher.goto(`${B}/Teacher/Assignments?courseId=${courseId}`);
await teacher.locator('a[href*="/Teacher/Assignments/Submissions/"]').first().click(); await teacher.waitForLoadState();
const submissionsUrl = teacher.url();
{
  const form = teacher.locator('form[action$="/Grade"]').first();
  await form.locator('[name=Score]').fill('5'); await form.locator('[name=Feedback]').fill('Түзетіңіз.');
  await form.locator('input[type=checkbox][name=RevisionRequired]').check();
  await Promise.all([teacher.waitForNavigation(), form.locator('button[type=submit]').click()]);
}
check(await totalXp(student) === 100, '50% + revision: XP жоқ');

S('Student қайта жібереді, Teacher 9/10 → +40 XP (студентке)');
await student.goto(assignmentUrl);
await student.fill('[name=TextAnswer]', 'Түзетілген нұсқа');
await submitIn(student, 'form[action*="/Student/Assignments/Submit"]');
await teacher.goto(submissionsUrl);
{
  const forms = teacher.locator('form[action$="/Grade"]');
  const ids = await forms.locator('input[name=SubmissionId]').evaluateAll(xs => xs.map(x => Number(x.value)));
  const form = forms.nth(ids.indexOf(Math.max(...ids)));
  await form.locator('[name=Score]').fill('9'); await form.locator('[name=Feedback]').fill('Жақсы.');
  const box = form.locator('input[type=checkbox][name=RevisionRequired]');
  if (await box.isChecked()) await box.uncheck();
  await Promise.all([teacher.waitForNavigation(), form.locator('button[type=submit]').click()]);
}
check(await totalXp(student) === 140, 'Тапсырма: 140 XP');
await shot(student, '04-student-dashboard-gamification', true);

S('XP тарихы: сүзгілер (тесттер, күн) және беттеу');
await student.goto(B + '/Student/Gamification/History');
await shot(student, '05-xp-history');
await student.goto(B + '/Student/Gamification/History?type=test');
check((await student.locator('.xp-timeline li').count()) === 1, 'XP тарихы: тест сүзгісі 1 жазба');
await student.goto(B + '/Student/Gamification/History?from=2099-01-01');
await expectText(student, 'Бұл сүзгі бойынша XP жазбасы жоқ');
await student.goto(B + '/Student/Gamification/History?from=bad-date');
await expectText(student, 'Күн форматы қате');

S('Жетістіктер беті: ашылған/жабық, прогресс, санаттар');
await student.goto(B + '/Student/Gamification/Achievements');
const unlocked = await student.locator('.achievement-card.unlocked').count();
const locked = await student.locator('.achievement-card.locked').count();
log('   unlocked cards =', unlocked, 'locked cards =', locked);
check(unlocked >= 6, 'Кемінде 6 жетістік ашылды (FIRST_STEP, FIRST_TEST, PERFECT_SCORE, FIRST_ASSIGNMENT, FIRST_COURSE, XP_100)');
await shot(student, '06-achievements', true);

S('Рейтинг: әдепкі бойынша қатыспайды → қосылады');
await student.goto(B + '/Student/Gamification/Leaderboard');
await expectText(student, 'Рейтингке қосылу');
await submitIn(student, 'form[action$="LeaderboardPreference"]');
await expectText(student, 'Сіздің орныңыз');

// ================= Student 2 =================
const student2 = await newPage();
S('Екінші студент тіркеліп, бір сабақ аяқтайды және рейтингке қосылады');
await register(student2, 'Бекзат Серікұлы', student2Email);
await student2.goto(`${B}/Courses?search=${encodeURIComponent(courseTitle)}`);
await student2.locator('article.course-card', { hasText: courseTitle }).locator('a.text-link').click(); await student2.waitForLoadState();
await Promise.all([student2.waitForNavigation(), student2.locator('form[action="/Courses/Enroll"] button').click()]);
await student2.goto(B + lessonHrefs[0]);
await submitIn(student2, 'form[action*="/Complete"]');
await student2.goto(B + '/Profile');
await student2.check('input[name=optIn]');
await student2.fill('#alias', 'Бекзат');
await submitIn(student2, 'form[action$="LeaderboardPreference"]');

S('Рейтинг: барлық уақыт / апта / курс; email көрсетілмейді');
await student.goto(B + '/Student/Gamification/Leaderboard');
const names = await student.locator('.leader-table tbody tr').allInnerTexts();
log('   rows =', names.map(x => x.replace(/\s+/g, ' ').trim()));
check(names.length >= 2 && names[0].includes('Айгерім Н.'), 'Айгерім бірінші орында');
check(names.some(x => x.includes('Бекзат')), 'Бекзат бүркеншік атпен көрсетілді');
check(!(await student.locator('.leader-table').innerHTML()).includes('@'), 'Рейтинг кестесінде email жоқ (жоғарғы панельде тек өз email-іңіз)');
await shot(student, '07-leaderboard');
await student.goto(B + '/Student/Gamification/Leaderboard?scope=week'); await expectText(student, 'Апта дүйсенбіден басталады');
await student.goto(`${B}/Student/Gamification/Leaderboard?scope=course&courseId=${courseId}`);
await expectText(student, 'Тек осы курсқа тіркелген студенттер');
await shot(student, '08-leaderboard-course');

S('Профильде XP, деңгей, жетістік, streak көрсетіледі');
await student.goto(B + '/Profile');
await expectText(student, 'Оқу жетістіктерім');
await shot(student, '09-profile-gamification', true);

// ================= Teacher есептері =================
S('Teacher dashboard: 30 күндік аналитика және график');
await teacher.goto(B + '/Teacher');
await expectText(teacher, 'Соңғы 30 күн');
check(await teacher.evaluate(() => typeof window.Chart === 'function' && document.querySelectorAll('canvas[data-chart]').length > 0), 'Chart.js жергілікті жүктелді');
await shot(teacher, '10-teacher-dashboard-analytics', true);

S('Есеп: жиынтық');
await teacher.goto(B + '/Teacher/Reports');
await expectText(teacher, 'Курстар бойынша');
await shot(teacher, '11-report-summary', true);

S('Есеп: курс прогресі + сүзгілер query string-те, тазалау сілтемесі');
await teacher.goto(`${B}/Teacher/Reports/Progress?CourseId=${courseId}&Status=completed&Sort=progress`);
await expectText(teacher, 'Айгерім Нұрланқызы');
{ const rows = await teacher.locator('table').filter({ hasText: 'Соңғы белсенділік' }).locator('tbody').innerText(); check(rows.includes('Айгерім') && !rows.includes('Бекзат'), 'Статус сүзгісі (completed) кестеге қолданылды'); }
await expectText(teacher, 'Сүзгіні тазалау');
await shot(teacher, '12-report-progress', true);

S('Есеп: тест нәтижелері және сұрақ қателері');
await teacher.goto(`${B}/Teacher/Reports/Tests?CourseId=${courseId}`);
await expectText(teacher, 'Қате жиі жіберілетін сұрақтар');
await shot(teacher, '13-report-tests', true);

S('Есеп: белсенділік (heatmap) — оқытушы бағалауы студент белсенділігіне кірмейді');
await teacher.goto(`${B}/Teacher/Reports/Activity?CourseId=${courseId}`);
check((await teacher.locator('.heatmap i[class^="l"]').count()) > 0, 'Heatmap ұяшықтары');
await shot(teacher, '14-report-activity', true);

S('Есеп: XP және жетістіктер (курс XP бөлек, жетістіктер платформа деңгейінде)');
await teacher.goto(`${B}/Teacher/Reports/Xp?CourseId=${courseId}`);
await expectText(teacher, 'Жетістіктер (платформа деңгейінде)');
await shot(teacher, '15-report-xp', true);

S('CSV export: BOM, ағымдағы сүзгі, email жоқ');
const csv = await teacher.request.get(`${B}/Teacher/Reports/Progress?CourseId=${courseId}&format=csv`);
const csvBytes = await csv.body();
check(csv.status() === 200 && csv.headers()['content-type'].startsWith('text/csv'), 'CSV жауабы');
check(csvBytes[0] === 0xEF && csvBytes[1] === 0xBB && csvBytes[2] === 0xBF, 'CSV UTF-8 BOM');
const csvText = csvBytes.toString('utf8');
check(csvText.includes('Айгерім Нұрланқызы') && !csvText.includes('@qadam.local'), 'CSV мазмұны: аты бар, email жоқ');

S('Teacher B бөтен курс есебін аша алмайды (404), CSV да жабық');
const teacherB = await newPage();
await login(teacherB, teacherBEmail, PASS);
const foreign = await teacherB.goto(`${B}/Teacher/Reports/Progress?CourseId=${courseId}`);
check(foreign.status() === 404, 'Бөтен курс есебі → 404');
const foreignCsv = await teacherB.request.get(`${B}/Teacher/Reports/Progress?CourseId=${courseId}&format=csv`);
check(foreignCsv.status() === 404, 'Бөтен курс CSV → 404');
problems.splice(0, problems.length, ...problems.filter(p => !(p.includes('404') && p.includes('Reports/Progress')))); // күтілген 404

S('Student Teacher есептеріне кіре алмайды');
await student.goto(B + '/Teacher/Reports');
check(student.url().includes('AccessDenied'), 'Student → AccessDenied');

// ================= Admin =================
S('Admin: геймификация жиынтығы, ledger тұтастығы, reconciliation idempotent');
await admin.goto(B + '/Admin');
await expectText(admin, 'Оқу және ойындандыру');
await shot(admin, '16-admin-dashboard', true);
await admin.goto(B + '/Admin/Gamification');
await expectText(admin, 'XP ledger тұтастығы');
await submitIn(admin, 'form[action$="/Reconcile"]');
await expectText(admin, 'жетіспейтін жазба жоқ');
await shot(admin, '17-admin-ledger-integrity', true);

// ================= Mobile + dark =================
S('Mobile 390px + dark: студент тақтасы, жетістіктер, рейтинг');
const mobile = await newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
await login(mobile, studentEmail, PASS);
await mobile.evaluate(() => localStorage.setItem('qadam-theme', 'dark'));
for (const [path, name] of [['/Student', '18-mobile-dark-dashboard'], ['/Student/Gamification/Achievements', '19-mobile-dark-achievements'], ['/Student/Gamification/Leaderboard', '20-mobile-dark-leaderboard'], ['/Student/Gamification/History', null]]) {
  await mobile.goto(B + path);
  check(await mobile.evaluate(() => document.documentElement.dataset.theme === 'dark'), `dark theme ${path}`);
  const o = await overflow(mobile); log(`   ${path} overflow =`, o);
  check(o <= 2, `mobile overflow ${path} = ${o}px`);
  if (name) await shot(mobile, name);
}

S('Mobile + dark: оқытушы есебі (Chart.js dark түстері) және light desktop');
const mobileTeacher = await newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
await login(mobileTeacher, teacherEmail, PASS);
await mobileTeacher.evaluate(() => localStorage.setItem('qadam-theme', 'dark'));
await mobileTeacher.goto(`${B}/Teacher/Reports/Activity?CourseId=${courseId}`);
const mo = await overflow(mobileTeacher); log('   reports overflow =', mo);
await shot(mobileTeacher, '21-mobile-dark-report');
await teacher.evaluate(() => localStorage.setItem('qadam-theme', 'dark'));
await teacher.goto(B + '/Teacher/Reports');
await shot(teacher, '22-desktop-dark-report-summary');
await teacher.evaluate(() => localStorage.setItem('qadam-theme', 'light'));

S('Шығу (POST logout)');
await logout(student); await logout(student2);
await browser.close();
console.log('\n' + checks.join('\n'));
log('ERR_ABORTED (навигация кезінде тоқтатылған, ақпарат үшін):', aborted.length);
log('PROBLEMS:', problems.length ? '\n' + problems.join('\n') : 'жоқ');
log(`E2E ${problems.length ? 'FAILED' : 'OK'} — қадамдар:`, step, '· тексерістер:', checks.length);
process.exit(problems.length ? 1 : 0);
