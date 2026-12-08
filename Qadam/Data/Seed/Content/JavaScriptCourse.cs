using Qadam.Models.Common;

namespace Qadam.Data.Seed.Content;

public static class JavaScriptCourse
{
    public static CourseSeed Seed { get; } = new(
        "JavaScript негіздері",
        "javascript-negizderi",
        "JavaScript синтаксисі, шарттар, массивтер, функциялар және DOM оқиғаларымен қауіпсіз жұмыс.",
        """
        JavaScript — браузерде орындалатын және веб-бетті интерактивті ететін тіл.
        Курс скриптті бетке қосудан, let/const айнымалыларынан басталып, шарттар, массив әдістері, функциялар және DOM оқиғаларын өңдеуге дейін жеткізеді.
        Ерекше назар қауіпсіздікке аударылады: пайдаланушы мәтінін textContent арқылы шығару және XSS-тен сақтану.
        """,
        CourseDifficulty.Beginner,
        [
            new TopicSeed("Тіл негіздері", "Скриптті қосу, консоль, айнымалылар және типтер.",
            [
                new LessonSeed("JavaScript-ті бетке қосу", ResourceType.TextLesson, """
                ## Түсіндірме
                JavaScript кодын бөлек .js файлына жазып, <script src="app.js" defer></script> арқылы қосу ұсынылады. defer атрибуты скриптті HTML толық жүктелгеннен кейін орындайды, сондықтан DOM элементтері дайын болады.

                Inline скрипттер мен onclick="..." атрибуттарынан аулақ болыңыз: олар кодты HTML-мен араластырады және Content Security Policy (CSP) қауіпсіздік саясатымен бөгеледі. Qadam платформасы да тек сыртқы скрипттерге рұқсат береді.

                ## Мысал
                ```html
                <!-- index.html -->
                <button id="helloBtn" type="button">Сәлемдесу</button>
                <script src="app.js" defer></script>
                ```

                ```javascript
                // app.js
                console.log("Скрипт жүктелді");
                document.getElementById("helloBtn")
                    .addEventListener("click", () => console.log("Сәлем, Qadam!"));
                ```

                Нәтижені браузердің DevTools → Console бөлімінен көресіз (F12).

                ## Қорытынды
                - Кодты бөлек файлда ұстаңыз және defer қолданыңыз.
                - console.log — жөндеудің (debug) ең қарапайым құралы.
                - Inline оқиға өңдеушілерінің орнына addEventListener қолданыңыз.

                ## Практикалық жаттығу
                Бетке скрипт қосып, консольге ағымдағы күн мен уақытты (new Date()) шығарыңыз. Кейін скриптте әдейі синтаксистік қате жасап, консольдегі хабарламаны оқыңыз.
                """),
                new LessonSeed("let, const және типтер", ResourceType.CodeExample, """
                ## Түсіндірме
                const — қайта меншіктелмейтін байланыс, let — өзгеретін айнымалы. Ескі var-ды қолданбаңыз: оның аймағы (scope) функцияға байланысты және күтпеген қателерге әкеледі. Негізгі типтер: number, string, boolean, null, undefined, object, array (объект түрі).

                == операторы салыстыру алдында типтерді түрлендіреді ("5" == 5 → true), ал === түрлендірмейді ("5" === 5 → false). Әрқашан === қолданыңыз.

                ## Мысал
                ```javascript
                const course = "JavaScript";
                let lessonsDone = 2;
                lessonsDone += 1;

                const student = { name: "Дәулет", xp: 40 };
                student.xp += 10;          // объект ішін өзгертуге болады
                // student = {};           // TypeError: const қайта меншіктелмейді

                console.log(typeof lessonsDone);   // "number"
                console.log("5" == 5, "5" === 5);  // true false
                console.log(`${student.name}: ${course}, ${lessonsDone} сабақ`);
                console.log(Number("42") + 1, Number("abc")); // 43 NaN
                ```

                ## Қорытынды
                - Әдепкі таңдау — const, мән өзгеретін болса — let.
                - Салыстыруда тек === және !== қолданыңыз.
                - Template literal (`...${}`) жолдарды құрастыруды жеңілдетеді.

                ## Практикалық жаттығу
                Тауар объектісін (name, price, quantity) жасап, жалпы бағасын есептеңіз және template literal арқылы шығарыңыз.
                """)
            ]),
            new TopicSeed("Шарттар және массивтер", "if/else, тернарлы оператор және массив әдістері.",
            [
                new LessonSeed("Шарттар", ResourceType.TextLesson, """
                ## Түсіндірме
                if/else if/else JavaScript-те C тектес тілдердегідей жұмыс істейді. Жалған (falsy) мәндер: false, 0, "", null, undefined, NaN. Қалғанының бәрі ақиқат (truthy).

                Тернарлы оператор (шарт ? a : b) қысқа таңдау үшін ыңғайлы. ?? (nullish coalescing) мән null немесе undefined болғанда ғана әдепкі мәнді береді, ал || кез келген falsy мәнде әдепкіні қояды.

                ## Мысал
                ```javascript
                const score = 74;
                let level;
                if (score >= 90) {
                    level = "Өте жақсы";
                } else if (score >= 70) {
                    level = "Жақсы";
                } else {
                    level = "Қайталау керек";
                }

                const passed = score >= 70 ? "өтті" : "өтпеді";

                const savedXp = 0;
                console.log(savedXp || 100);  // 100 — 0 falsy болғандықтан
                console.log(savedXp ?? 100);  // 0   — тек null/undefined ауыстырылады
                ```

                ## Қорытынды
                - Шарттарда === қолданыңыз.
                - ?? нөлдік, бірақ дұрыс мәндерді (0, "") сақтайды.
                - Ұзын if тізбегінің орнына кейде объект-кесте немесе switch түсініктірек.

                ## Практикалық жаттығу
                Сағатты (0–23) енгізіп, «Қайырлы таң / күн / кеш / түн» сәлемдесуін шығаратын функция жазыңыз; қате мән үшін хабарлама берілсін.
                """),
                new LessonSeed("Массивтер және әдістері", ResourceType.CodeExample, """
                ## Түсіндірме
                Массив — реттелген мәндер тізімі. push/pop соңына қосып-алады, length ұзындықты береді. Функционалдық әдістер жаңа массив немесе мән қайтарады және бастапқы массивті өзгертпейді: map (түрлендіру), filter (сүзу), reduce (жинақтау), find (бірінші сәйкесін табу), some/every (шартты тексеру).

                ## Мысал
                ```javascript
                const attempts = [
                    { test: "HTML", percent: 80 },
                    { test: "CSS", percent: 55 },
                    { test: "JS", percent: 92 }
                ];

                const passed = attempts.filter(a => a.percent >= 70);
                const names = passed.map(a => a.test);                 // ["HTML", "JS"]
                const avg = attempts.reduce((sum, a) => sum + a.percent, 0) / attempts.length;
                const firstFail = attempts.find(a => a.percent < 70);  // { test: "CSS", ... }

                console.log(names, avg.toFixed(1), firstFail?.test);
                console.log(attempts.every(a => a.percent > 50));      // true
                ```

                ?. (optional chaining) мән undefined болса, қате бермей undefined қайтарады.

                ## Қорытынды
                - map/filter/reduce — циклдердің қысқа және түсінікті баламасы.
                - sort() бастапқы массивті өзгертеді; сандарды сұрыптауға (a, b) => a - b функциясы керек.
                - Деректерді өзгертпей, жаңа массив құру қателерді азайтады.

                ## Практикалық жаттығу
                Студенттер массивінен (name, xp) XP-і 100-ден асатындардың аттарын алфавит бойынша сұрыптап, жалпы XP қосындысын есептеңіз.
                """)
            ]),
            new TopicSeed("Функциялар және DOM", "Функциялар, DOM элементтерімен жұмыс және оқиғаларды өңдеу.",
            [
                new LessonSeed("Функциялар", ResourceType.TextLesson, """
                ## Түсіндірме
                Функцияны жариялау (function name() {}) немесе бағыттауыш функция (const name = () => {}) түрінде жазуға болады. Параметрлерге әдепкі мән беруге болады. Функция басқа функцияны аргумент ретінде қабылдай алады — map, filter, addEventListener дәл осылай жұмыс істейді (callback).

                Таза (pure) функция бірдей кірісте әрқашан бірдей нәтиже береді және сыртқы күйді өзгертпейді — мұндай функцияларды тестілеу оңай.

                ## Мысал
                ```javascript
                function percent(earned, max) {
                    if (max === 0) return 0;
                    return Math.round((earned / max) * 100);
                }

                const grade = (p, passMark = 70) => (p >= passMark ? "Өтті" : "Өтпеді");

                function applyToAll(values, fn) {
                    return values.map(fn);
                }

                console.log(percent(7, 10));                    // 70
                console.log(grade(65), grade(65, 60));          // Өтпеді Өтті
                console.log(applyToAll([1, 2, 3], x => x * 10)); // [10, 20, 30]
                ```

                ## Қорытынды
                - Бағыттауыш функция қысқа callback-тер үшін ыңғайлы.
                - Әдепкі параметр шақыруды жеңілдетеді.
                - Шекаралық жағдайларды (нөлге бөлу) функция ішінде тексеріңіз.

                ## Практикалық жаттығу
                debounce(fn, ms) функциясын жазыңыз: ол fn-ді соңғы шақырудан кейін ms миллисекунд өткенде ғана орындасын (setTimeout/clearTimeout).
                """),
                new LessonSeed("DOM оқиғалары және қауіпсіз шығару", ResourceType.CodeExample, """
                ## Түсіндірме
                DOM (Document Object Model) — HTML құжатының JavaScript-ке қолжетімді ағаш құрылымы. Элементті querySelector арқылы табамыз, addEventListener арқылы оқиғаға (click, input, submit) жауап береміз.

                Қауіпсіздік: пайдаланушы енгізген мәтінді innerHTML арқылы шығарсаңыз, оның ішіндегі <script> немесе <img onerror=...> орындалуы мүмкін — бұл XSS шабуылы. Мәтінді әрқашан textContent арқылы шығарыңыз.

                ## Мысал
                ```html
                <form id="noteForm">
                    <label for="note">Жазба</label>
                    <input id="note" required maxlength="100">
                    <button type="submit">Қосу</button>
                </form>
                <ul id="notes"></ul>
                ```

                ```javascript
                const form = document.querySelector("#noteForm");
                const input = document.querySelector("#note");
                const list = document.querySelector("#notes");

                form.addEventListener("submit", (event) => {
                    event.preventDefault();             // бетті қайта жүктемеу
                    const text = input.value.trim();
                    if (!text) return;

                    const li = document.createElement("li");
                    li.textContent = text;              // XSS-тен қауіпсіз
                    list.append(li);
                    input.value = "";
                    input.focus();
                });
                ```

                ## Қорытынды
                - querySelector CSS селекторларын қабылдайды.
                - event.preventDefault() форманың әдепкі жіберілуін тоқтатады.
                - Пайдаланушы мәтіні үшін тек textContent, ешқашан innerHTML емес.

                ## Практикалық жаттығу
                Тапсырмалар тізімін (todo) жасаңыз: қосу, орындалды деп белгілеу (класс ауыстыру) және өшіру батырмалары болсын. Тізімді localStorage-те сақтаңыз.
                """)
            ])
        ],
        [
            new TestSeed("JavaScript: айнымалылар, типтер және шарттар", "let/const, типтер, салыстыру және шарттар бойынша 5 сұрақ.",
            [
                new QuestionSeed("Қайта меншіктелмейтін айнымалыны жариялайтын кілт сөз қайсы?", "const байланысын қайта меншіктеуге болмайды.", ["var", "let", "const", "static"], 2),
                new QuestionSeed("\"5\" === 5 өрнегінің нәтижесі қандай?", "=== типтерді түрлендірмейді: string пен number тең емес.", ["true", "false", "undefined", "TypeError"], 1),
                QuestionSeed.TrueFalse("Скрипттегі defer атрибуты оны HTML толық талданғаннан кейін орындауға мүмкіндік береді.", "Дұрыс: defer скриптті құжат талданғаннан кейін, рет бойынша орындайды.", true),
                new QuestionSeed("const xp = 0; console.log(xp ?? 50); нәтижесі қандай?", "?? тек null/undefined болғанда әдепкі мәнді береді; 0 сақталады.", ["50", "0", "null", "undefined"], 1),
                new QuestionSeed("Төмендегілердің қайсысы falsy мән емес?", "\"0\" — бос емес жол, сондықтан truthy.", ["0", "\"\"", "null", "\"0\""], 3)
            ]),
            new TestSeed("JavaScript: массивтер, функциялар және DOM", "Массив әдістері, функциялар және DOM оқиғалары бойынша 5 сұрақ.",
            [
                new QuestionSeed("Шартқа сай элементтерден жаңа массив қайтаратын әдіс қайсы?", "filter шарт true болған элементтерден жаңа массив құрады.", ["map", "filter", "reduce", "forEach"], 1),
                new QuestionSeed("[1, 2, 3].map(x => x * 2) нәтижесі қандай?", "map әр элементті түрлендіреді.", ["[1, 2, 3]", "[2, 4, 6]", "12", "[3, 4, 5]"], 1),
                QuestionSeed.TrueFalse("Пайдаланушы енгізген мәтінді бетке шығару үшін innerHTML қолдану қауіпсіз.", "Жалған: innerHTML XSS-ке жол ашады, textContent қолдану керек.", false),
                new QuestionSeed("Форманың бетті қайта жүктейтін әдепкі жіберілуін қалай тоқтатады?", "event.preventDefault() оқиғаның әдепкі әрекетін болдырмайды.", ["return false;", "event.stop()", "event.preventDefault()", "form.cancel()"], 2),
                new QuestionSeed("Элементке click оқиғасын өңдеуші қосудың ұсынылатын тәсілі қайсы?", "addEventListener бірнеше өңдеушіге рұқсат береді және CSP-мен үйлесімді.", ["onclick=\"...\" атрибуты", "addEventListener(\"click\", ...)", "document.write", "setInterval"], 1)
            ])
        ],
        new AssignmentSeed("JavaScript: интерактивті тест-квиз",
            "Бетте 5 сұрақтан тұратын квиз жасаңыз: сұрақтар JavaScript массивінде сақталсын, пайдаланушы жауап таңдап, «Келесі» батырмасымен өтсін. Соңында дұрыс жауап саны мен пайызы көрсетілсін.",
            """
            1. Сұрақтарды объектілер массиві ретінде сақтаңыз (text, options, correctIndex).
            2. DOM-ды createElement және textContent арқылы құрыңыз, innerHTML-ге пайдаланушы деректерін қоспаңыз.
            3. Нәтижені есептеуді бөлек таза функцияға шығарыңыз.
            4. HTML және JS кодын жіберіңіз немесе repository сілтемесін беріңіз. Код платформада орындалмайды.
            """)
    );
}
