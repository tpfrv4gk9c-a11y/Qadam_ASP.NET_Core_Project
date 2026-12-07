using Qadam.Models.Common;

namespace Qadam.Data.Seed.Content;

public static class HtmlCssCourse
{
    public static CourseSeed Seed { get; } = new(
        "HTML және CSS",
        "html-css",
        "Семантикалық HTML, CSS селекторлары, box model, Flexbox/Grid және responsive дизайн.",
        """
        Курс веб-беттің құрылымын HTML арқылы, ал сыртқы көрінісін CSS арқылы құруды үйретеді.
        Семантикалық тегтер мен қолжетімділік (accessibility) негіздерінен бастап, селекторлар, box model, Flexbox, Grid және media query тақырыптарына дейін өтеміз.
        Соңында мобильді құрылғыда да дұрыс көрінетін бет жасай аласыз.
        """,
        CourseDifficulty.Beginner,
        [
            new TopicSeed("HTML семантикасы", "HTML құжатының құрылымы, семантикалық тегтер және формалар.",
            [
                new LessonSeed("HTML құжатының құрылымы", ResourceType.TextLesson, """
                ## Түсіндірме
                HTML (HyperText Markup Language) — веб-беттің мазмұны мен құрылымын сипаттайтын белгілеу тілі. Құжат <!DOCTYPE html> жарияламасынан басталады; <html> ішінде <head> (метадеректер: атау, кодировка, стильдер) және <body> (көрінетін мазмұн) болады.

                lang атрибуты беттің тілін көрсетеді — экраннан оқитын бағдарламалар мен іздеу жүйелері үшін маңызды. <meta name="viewport"> мобильді құрылғыда беттің дұрыс масштабталуына жауап береді.

                ## Мысал
                ```html
                <!DOCTYPE html>
                <html lang="kk">
                <head>
                    <meta charset="utf-8">
                    <meta name="viewport" content="width=device-width, initial-scale=1">
                    <title>Менің алғашқы бетім</title>
                </head>
                <body>
                    <h1>Сәлем, веб!</h1>
                    <p>Бұл <strong>маңызды</strong> мәтін және <a href="https://developer.mozilla.org">сілтеме</a>.</p>
                    <img src="logo.png" alt="Qadam логотипі">
                </body>
                </html>
                ```

                ## Қорытынды
                - <head> — браузерге арналған ақпарат, <body> — пайдаланушы көретін мазмұн.
                - Әр суретте мағыналы alt мәтіні болуы керек.
                - Тақырыптар h1-ден h6-ға дейін иерархиялық ретпен қолданылады.

                ## Практикалық жаттығу
                Өзіңіз туралы бет жасаңыз: h1 тақырып, екі абзац, сүйікті үш пәннің ul тізімі және бір сыртқы сілтеме болсын.
                """),
                new LessonSeed("Семантикалық тегтер және формалар", ResourceType.CodeExample, """
                ## Түсіндірме
                Семантикалық тегтер мазмұнның мағынасын білдіреді: <header>, <nav>, <main>, <section>, <article>, <aside>, <footer>. Олар беттің құрылымын экраннан оқу бағдарламаларына және іздеу жүйелеріне түсінікті етеді. Барлық нәрсені <div>-пен жазу — жиі кездесетін қате.

                Формада әр <input>-қа <label for="..."> байланыстырылуы керек: бұл қолжетімділікті арттырады және белгіні басқанда өріс белсенді болады.

                ## Мысал
                ```html
                <header>
                    <nav aria-label="Негізгі мәзір">
                        <a href="/">Басты бет</a>
                        <a href="/courses">Курстар</a>
                    </nav>
                </header>
                <main>
                    <article>
                        <h1>Тіркелу</h1>
                        <form action="/register" method="post">
                            <label for="email">Email</label>
                            <input id="email" name="email" type="email" required>

                            <label for="level">Деңгей</label>
                            <select id="level" name="level">
                                <option>Бастауыш</option>
                                <option>Орта</option>
                            </select>
                            <button type="submit">Жіберу</button>
                        </form>
                    </article>
                </main>
                <footer>© 2026</footer>
                ```

                ## Қорытынды
                - Семантикалық тег мазмұнның рөлін сипаттайды, div — тек топтау үшін.
                - type="email", required сияқты атрибуттар браузерде алғашқы тексеруді береді, бірақ серверде қайта тексеру міндетті.
                - label мен input id арқылы байланысады.

                ## Практикалық жаттығу
                Жаңалықтар бетінің құрылымын header, nav, main, екі article және footer тегтерімен белгілеңіз.
                """)
            ]),
            new TopicSeed("CSS негіздері", "Селекторлар, каскад, ерекшелік және box model.",
            [
                new LessonSeed("CSS селекторлары және каскад", ResourceType.TextLesson, """
                ## Түсіндірме
                CSS (Cascading Style Sheets) элементтердің көрінісін анықтайды. Ереже селектор мен қасиеттер блогынан тұрады. Негізгі селекторлар: тег (p), класс (.card), id (#main), ұрпақ (nav a), псевдокласс (a:hover, input:focus).

                Бір элементке бірнеше ереже сәйкес келсе, ерекшелігі (specificity) жоғары ереже жеңеді: id > класс > тег. Ерекшелігі тең болса, кейін жазылғаны қолданылады — бұл «каскад».

                ## Мысал
                ```css
                p {
                    color: #333;
                    line-height: 1.6;
                }

                .card {
                    background: #fff;
                    border-radius: 12px;
                }

                nav a:hover,
                nav a:focus-visible {
                    color: #7257f5;
                    text-decoration: underline;
                }
                ```

                CSS-ті бөлек .css файлында ұстап, <link rel="stylesheet" href="style.css"> арқылы қосу ұсынылады.

                ## Қорытынды
                - Класс селекторлары қайта қолдануға ең ыңғайлы.
                - !important қолдануды азайтыңыз: ол каскадты түсінуді қиындатады.
                - :focus-visible пернетақтамен жұмыс істейтін пайдаланушыларға маңызды.

                ## Практикалық жаттығу
                Үш түсті батырма стилін (.btn, .btn-primary, .btn-danger) жазыңыз; hover және focus күйлері болсын.
                """),
                new LessonSeed("Box model", ResourceType.CodeExample, """
                ## Түсіндірме
                Әр HTML элементі төртбұрышты қорап ретінде көрсетіледі: content (мазмұн), padding (ішкі шегініс), border (жиек), margin (сыртқы шегініс). Әдепкі бойынша width тек content-ке қатысты, сондықтан padding пен border элементті үлкейтеді. box-sizing: border-box бұл есептеуді интуитивті етеді.

                ## Мысал
                ```css
                *, *::before, *::after {
                    box-sizing: border-box;
                }

                .card {
                    width: 300px;          /* padding пен border осы 300px ішінде */
                    padding: 20px;
                    border: 2px solid #e4dfff;
                    margin: 16px auto;     /* көлденең центрлеу */
                }

                .badge {
                    display: inline-block; /* inline, бірақ padding/width жұмыс істейді */
                    padding: 4px 10px;
                }
                ```

                display қасиеті маңызды: block элемент толық енді алады, inline мәтін ағынында тұрады, inline-block екеуінің қасиетін біріктіреді.

                ## Қорытынды
                - Нақты ені = content + padding + border (+ margin сыртта).
                - border-box жобаның басында бір рет орнатылады.
                - Тігінен көрші margin-дер біріктіріледі (margin collapsing).

                ## Практикалық жаттығу
                Профиль карточкасын жасаңыз: ені 320px, ішкі шегініс 24px, жұқа жиек және бетте ортаға орналасқан болсын. DevTools арқылы box model-ді тексеріңіз.
                """)
            ]),
            new TopicSeed("Responsive интерфейс", "Flexbox, Grid және media query арқылы бейімделгіш макет.",
            [
                new LessonSeed("Flexbox және Grid", ResourceType.TextLesson, """
                ## Түсіндірме
                Flexbox — бір өлшемді (жол немесе баған) орналасу жүйесі: элементтерді туралау және бос орынды бөлу үшін ыңғайлы (мәзір, батырмалар қатары). Grid — екі өлшемді жүйе: жолдар мен бағандардан тұратын торды сипаттайды (карточкалар торы, бет макеті).

                Негізгі Flexbox қасиеттері: display: flex, justify-content (негізгі ось), align-items (көлденең ось), gap, flex-wrap. Grid үшін: display: grid, grid-template-columns, gap.

                ## Мысал
                ```css
                .toolbar {
                    display: flex;
                    justify-content: space-between;
                    align-items: center;
                    gap: 12px;
                }

                .course-grid {
                    display: grid;
                    grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
                    gap: 20px;
                }
                ```

                repeat(auto-fit, minmax(240px, 1fr)) экран еніне қарай баған санын автоматты өзгертеді — media query-сіз-ақ бейімделгіш тор.

                ## Қорытынды
                - Flexbox — бір бағыттағы туралау, Grid — тор.
                - gap элементтер арасына margin-сіз аралық береді.
                - Qadam курс каталогы да auto-fit Grid торын қолданады.

                ## Практикалық жаттығу
                Header жасаңыз: логотип солда, мәзір ортада, «Кіру» батырмасы оңда болсын (Flexbox). Астына 6 карточкадан тұратын Grid тор қосыңыз.
                """),
                new LessonSeed("Media query және mobile-first", ResourceType.CodeExample, """
                ## Түсіндірме
                Media query экран еніне немесе басқа құрылғы сипаттамасына қарай әртүрлі стиль қолдануға мүмкіндік береді. Mobile-first тәсілінде алдымен шағын экранға арналған қарапайым стиль жазылады, ал үлкен экрандарға min-width арқылы толықтырулар қосылады.

                prefers-color-scheme media feature пайдаланушының қараңғы режим таңдауын анықтайды.

                ## Мысал
                ```css
                .layout {
                    display: grid;
                    grid-template-columns: 1fr;   /* мобильді: бір баған */
                    gap: 16px;
                }

                @media (min-width: 768px) {
                    .layout {
                        grid-template-columns: 240px 1fr;   /* планшет: sidebar + мазмұн */
                    }
                }

                @media (min-width: 1200px) {
                    .layout {
                        grid-template-columns: 260px 1fr 300px;
                    }
                }

                @media (prefers-color-scheme: dark) {
                    body { background: #0d0c22; color: #f1efff; }
                }
                ```

                ## Қорытынды
                - <meta name="viewport"> болмаса, media query мобильді құрылғыда дұрыс жұмыс істемейді.
                - Mobile-first — min-width, desktop-first — max-width.
                - Беттерді браузердің құрылғы режимінде әртүрлі енде тексеріңіз.

                ## Практикалық жаттығу
                Үш бағанды desktop макетін жасап, 768px-ден тар экранда бір бағанға, ал мәзірді тігінен орналасатындай етіңіз.
                """)
            ])
        ],
        [
            new TestSeed("HTML: құрылым және семантика", "HTML құжаты, семантикалық тегтер және формалар бойынша 5 сұрақ.",
            [
                new QuestionSeed("Беттің негізгі, бірегей мазмұнын белгілейтін семантикалық тег қайсы?", "<main> беттің негізгі мазмұнын білдіреді және бетте бір рет қолданылады.", ["<section>", "<main>", "<div>", "<aside>"], 1),
                new QuestionSeed("<img> тегінде экраннан оқитын бағдарламалар үшін қай атрибут міндетті?", "alt суреттің мәтіндік сипаттамасын береді.", ["title", "src", "alt", "name"], 2),
                QuestionSeed.TrueFalse("<head> ішіндегі мазмұн бетте пайдаланушыға тікелей көрінеді.", "Жалған: <head> метадеректерді сақтайды, көрінетін мазмұн <body>-де.", false),
                new QuestionSeed("label элементін input өрісімен қалай байланыстырады?", "label-дің for атрибуты input-тың id мәніне тең болады.", ["label name = input name", "label for = input id", "label class = input class", "Байланыстыру мүмкін емес"], 1),
                new QuestionSeed("Мобильді құрылғыда беттің дұрыс масштабталуы үшін қай тег қажет?", "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">.", ["<meta charset>", "<meta name=\"viewport\">", "<link rel=\"icon\">", "<base>"], 1)
            ]),
            new TestSeed("CSS: селекторлар, box model және макет", "CSS селекторлары, box model, Flexbox/Grid және media query бойынша 5 сұрақ.",
            [
                new QuestionSeed("Ерекшелігі (specificity) ең жоғары селектор қайсы?", "id селекторы класс пен тег селекторларынан күшті.", ["p", ".card", "#main", "*"], 2),
                new QuestionSeed("box-sizing: border-box орнатылғанда width нені қамтиды?", "border-box кезінде width = content + padding + border.", ["Тек content", "content + padding + border", "content + margin", "Тек padding"], 1),
                new QuestionSeed("Екі өлшемді (жол және баған) тор құруға арналған жүйе қайсы?", "Grid екі өлшемді, Flexbox бір өлшемді.", ["Flexbox", "Grid", "float", "position: absolute"], 1),
                QuestionSeed.TrueFalse("Mobile-first тәсілінде үлкен экрандарға арналған стильдер әдетте min-width media query арқылы қосылады.", "Дұрыс: алдымен мобильді стиль, кейін min-width арқылы кеңейту.", true),
                new QuestionSeed("Flexbox-та элементтерді негізгі ось бойымен туралайтын қасиет қайсы?", "justify-content негізгі ось, align-items көлденең ось бойынша туралайды.", ["align-items", "justify-content", "flex-wrap", "grid-gap"], 1)
            ])
        ],
        new AssignmentSeed("HTML/CSS: responsive курс бетінің макеті",
            "Бір курсқа арналған бет жасаңыз: header (логотип және мәзір), курс туралы негізгі бөлім, 6 сабақ карточкасынан тұратын тор және footer. Бет 360px, 768px және 1280px енде дұрыс көрінсін.",
            """
            1. Тек семантикалық тегтерді қолданыңыз; барлық суретте alt болсын.
            2. Карточкалар торы үшін Grid, header үшін Flexbox қолданыңыз.
            3. Кемінде бір media query жазыңыз.
            4. HTML және CSS кодын код өрісіне қойыңыз немесе GitHub Pages/repository сілтемесін беріңіз.
            """)
    );
}
