using Qadam.Models.Common;

namespace Qadam.Data.Seed.Content;

public static class SqlCourse
{
    public static CourseSeed Seed { get; } = new(
        "SQL және деректер базасы",
        "sql-derekter-bazasy",
        "Реляциялық модель, кілттер, SELECT сұраныстары, JOIN және GROUP BY.",
        """
        Курс реляциялық деректер базасының құрылымын түсіндіреді: кесте, жол, баған, primary және foreign key.
        Одан кейін SELECT, WHERE, ORDER BY, JOIN және GROUP BY арқылы нақты сұрақтарға жауап беретін сұраныстар жазуды үйренесіз.
        Барлық мысалдар бір оқу платформасының students, courses және enrollments кестелеріне негізделген.
        """,
        CourseDifficulty.Beginner,
        [
            new TopicSeed("Реляциялық модель", "Кестелер, жолдар, бағандар және кілттер арқылы деректер тұтастығы.",
            [
                new LessonSeed("Кесте, жол және баған", ResourceType.TextLesson, """
                ## Түсіндірме
                Реляциялық деректер базасы деректерді кестелерде сақтайды. Кесте — бір түрдегі нысандар жиыны (мысалы, студенттер). Баған (атрибут) нысанның бір қасиетін сипаттайды және белгілі типке ие (INTEGER, TEXT, DATE). Жол (жазба) — бір нақты нысан.

                Жақсы жобаланған кестеде әр баған бір ғана мәнді сақтайды және деректер қайталанбайды. Мысалы, курс атауын әр студенттің жолына жазудың орнына, бөлек courses кестесін жасаймыз.

                ## Мысал
                ```sql
                CREATE TABLE students (
                    id         INTEGER PRIMARY KEY,
                    full_name  TEXT    NOT NULL,
                    email      TEXT    NOT NULL UNIQUE,
                    birth_year INTEGER CHECK (birth_year > 1900)
                );

                INSERT INTO students (full_name, email, birth_year)
                VALUES ('Аружан Сапар', 'aruzhan@example.com', 2007);
                ```

                NOT NULL бос мәнге тыйым салады, UNIQUE қайталануға жол бермейді, CHECK мәннің шартқа сай болуын тексереді.

                ## Қорытынды
                - Кесте = нысан түрі, жол = нақты нысан, баған = қасиет.
                - Шектеулер (constraints) деректердің дұрыстығын база деңгейінде қорғайды.
                - Деректерді қайталамау (нормализация) жаңарту қателерін азайтады.

                ## Практикалық жаттығу
                courses кестесін жобалаңыз: id, title (бос болмасын), level (тек 'beginner', 'intermediate', 'advanced'), created_at бағандары болсын.
                """),
                new LessonSeed("Primary және Foreign Key", ResourceType.CodeExample, """
                ## Түсіндірме
                Primary key (PK) кестедегі әр жолды бірегей анықтайды және NULL бола алмайды. Foreign key (FK) бір кестенің бағанын басқа кестенің PK-сына байланыстырады және жоқ жазбаға сілтеме жасауға жол бермейді — бұл сілтемелік тұтастық (referential integrity).

                Көп-көпке (many-to-many) байланыс аралық кесте арқылы жасалады: бір студент көп курсқа, бір курсқа көп студент тіркеле алады.

                ## Мысал
                ```sql
                CREATE TABLE enrollments (
                    id          INTEGER PRIMARY KEY,
                    student_id  INTEGER NOT NULL REFERENCES students(id),
                    course_id   INTEGER NOT NULL REFERENCES courses(id),
                    enrolled_at TEXT    NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    UNIQUE (student_id, course_id)
                );

                -- Қате: 999 id-лі студент жоқ болса, FK бұл жолды қабылдамайды
                INSERT INTO enrollments (student_id, course_id) VALUES (999, 1);
                ```

                UNIQUE (student_id, course_id) бір студенттің бір курсқа екі рет тіркелуіне жол бермейді. Qadam платформасында да дәл осындай unique index қолданылады.

                ## Қорытынды
                - PK — жолдың бірегей идентификаторы.
                - FK — кестелер арасындағы байланыс және тұтастық кепілі.
                - Құрама UNIQUE шектеу бизнес-ережені база деңгейінде бекітеді.

                ## Практикалық жаттығу
                tests және test_attempts кестелерін жобалаңыз: әр attempt бір студентке және бір тестке FK арқылы байланыссын, балл 0-ден кем болмасын.
                """)
            ]),
            new TopicSeed("Сұраныстар", "SELECT, WHERE, ORDER BY және қауіпсіз параметрлі сұраныстар.",
            [
                new LessonSeed("SELECT негіздері", ResourceType.TextLesson, """
                ## Түсіндірме
                SELECT кестеден деректерді оқиды. Қажет бағандарды атап шығу (SELECT * орнына) сұранысты жылдамдатады және нәтижені түсінікті етеді. AS арқылы бағанға лақап ат беруге болады, DISTINCT қайталанатын жолдарды алып тастайды, LIMIT нәтиже санын шектейді.

                ## Мысал
                ```sql
                SELECT full_name AS name, email
                FROM students
                LIMIT 10;

                SELECT DISTINCT birth_year
                FROM students;

                SELECT COUNT(*) AS total_students
                FROM students;
                ```

                COUNT, SUM, AVG, MIN, MAX — агрегаттық функциялар: олар көп жолдан бір мән есептейді.

                ## Қорытынды
                - SELECT бағандар → FROM кесте — сұраныстың негізгі қаңқасы.
                - DISTINCT бірегей мәндерді қайтарады.
                - Агрегаттық функциялар жиынтық статистика береді.

                ## Практикалық жаттығу
                courses кестесінен курс атауларын және жалпы курс санын шығаратын екі сұраныс жазыңыз.
                """),
                new LessonSeed("WHERE және ORDER BY", ResourceType.CodeExample, """
                ## Түсіндірме
                WHERE жолдарды шарт бойынша сүзеді: =, <>, <, >, BETWEEN, IN, LIKE, IS NULL. ORDER BY нәтижені сұрыптайды (ASC — өсу, DESC — кему).

                Маңызды қауіпсіздік ережесі: пайдаланушы енгізген мәнді SQL мәтініне жолдарды біріктіру арқылы ешқашан қоспаңыз. Бұл SQL Injection шабуылына жол ашады. Оның орнына параметрлі сұраныс қолданылады — Qadam-дағы EF Core барлық сұраныстарды осылай жасайды.

                ## Мысал
                ```sql
                SELECT full_name, birth_year
                FROM students
                WHERE birth_year BETWEEN 2005 AND 2008
                  AND email LIKE '%@example.com'
                ORDER BY birth_year DESC, full_name ASC;

                -- Қауіпсіз параметрлі сұраныс (мән бөлек беріледі):
                SELECT id, full_name FROM students WHERE email = @email;
                ```

                ## Қорытынды
                - WHERE — сүзу, ORDER BY — сұрыптау.
                - LIKE '%мәтін%' ішінен іздейді, % — кез келген таңбалар тізбегі.
                - NULL-ды = NULL емес, IS NULL арқылы тексереміз.
                - Пайдаланушы мәндерін тек параметр ретінде беріңіз.

                ## Практикалық жаттығу
                Email-і бос емес және 2006 жылдан кейін туған студенттерді аты бойынша алфавиттік ретпен шығарыңыз.
                """)
            ]),
            new TopicSeed("Байланыстар мен топтау", "JOIN арқылы кестелерді біріктіру және GROUP BY арқылы есеп шығару.",
            [
                new LessonSeed("JOIN", ResourceType.TextLesson, """
                ## Түсіндірме
                JOIN бірнеше кестедегі байланысқан жолдарды бір нәтижеге біріктіреді. INNER JOIN екі кестеде де сәйкестігі бар жолдарды ғана қайтарады. LEFT JOIN сол жақ кестенің барлық жолын қайтарады, оң жақта сәйкестік болмаса, NULL қояды.

                ## Мысал
                Қай студент қай курсқа тіркелген:

                ```sql
                SELECT s.full_name, c.title, e.enrolled_at
                FROM enrollments AS e
                INNER JOIN students AS s ON s.id = e.student_id
                INNER JOIN courses  AS c ON c.id = e.course_id
                ORDER BY e.enrolled_at DESC;

                -- Ешбір курсқа тіркелмеген студенттер:
                SELECT s.full_name
                FROM students AS s
                LEFT JOIN enrollments AS e ON e.student_id = s.id
                WHERE e.id IS NULL;
                ```

                ## Қорытынды
                - ON шарты кестелер қалай байланысатынын көрсетеді (әдетте FK = PK).
                - INNER JOIN — тек сәйкестер, LEFT JOIN — сол жақтың бәрі.
                - Кесте лақап аттары (s, c, e) ұзын сұраныстарды оқуды жеңілдетеді.

                ## Практикалық жаттығу
                Әр тест әрекеті үшін студент атын, тест атауын және пайызын шығаратын JOIN сұранысын жазыңыз.
                """),
                new LessonSeed("GROUP BY және HAVING", ResourceType.CodeExample, """
                ## Түсіндірме
                GROUP BY жолдарды бір немесе бірнеше баған бойынша топтайды, ал агрегаттық функция әр топ үшін бөлек есептеледі. HAVING — топтарды сүзу (WHERE топтауға дейін, HAVING топтаудан кейін жұмыс істейді).

                ## Мысал
                Әр курстағы студент саны және тек 5-тен көп студенті бар курстар:

                ```sql
                SELECT c.title, COUNT(e.id) AS students
                FROM courses AS c
                LEFT JOIN enrollments AS e ON e.course_id = c.id
                GROUP BY c.id, c.title
                HAVING COUNT(e.id) > 5
                ORDER BY students DESC;

                -- Әр тест бойынша орташа нәтиже:
                SELECT test_id, ROUND(AVG(percentage), 1) AS avg_percent, COUNT(*) AS attempts
                FROM test_attempts
                WHERE is_completed = 1
                GROUP BY test_id;
                ```

                ## Қорытынды
                - SELECT ішіндегі агрегатталмаған баған GROUP BY-да болуы керек.
                - WHERE жолдарды, HAVING топтарды сүзеді.
                - Оқытушы dashboard-ындағы жиынтық есептер дәл осындай сұраныстарға негізделеді.

                ## Практикалық жаттығу
                Әр студенттің аяқтаған тест саны мен орташа пайызын есептеп, орташа пайызы 70-тен төмен студенттерді ғана шығарыңыз.
                """)
            ])
        ],
        [
            new TestSeed("SQL: реляциялық модель және SELECT", "Кестелер, кілттер, SELECT және WHERE бойынша 5 сұрақ.",
            [
                new QuestionSeed("Кестедегі әр жолды бірегей анықтайтын баған қалай аталады?", "Primary key әр жолды бірегей анықтайды және NULL бола алмайды.", ["Foreign key", "Primary key", "Index", "Default"], 1),
                new QuestionSeed("Foreign key-дің негізгі міндеті қандай?", "FK басқа кестедегі бар жазбаға сілтеме жасауды талап етеді — сілтемелік тұтастық.", ["Сұранысты жылдамдату", "Сілтемелік тұтастықты қамтамасыз ету", "Мәнді шифрлау", "Жолдарды сұрыптау"], 1),
                new QuestionSeed("Тек бірегей мәндерді қайтару үшін SELECT-ке не қосылады?", "DISTINCT қайталанатын жолдарды алып тастайды.", ["UNIQUE", "DISTINCT", "ONLY", "SINGLE"], 1),
                QuestionSeed.TrueFalse("NULL мәнін тексеру үшін WHERE email = NULL жазу дұрыс.", "Жалған: NULL кез келген салыстыруда белгісіз нәтиже береді; IS NULL қолдану керек.", false),
                new QuestionSeed("Пайдаланушы енгізген мәнді SQL сұранысына қауіпсіз беру тәсілі қайсы?", "Параметрлі сұраныс мәнді SQL мәтінінен бөлек жібереді, SQL Injection-ның алдын алады.", ["Жолдарды біріктіру (+)", "Параметрлі сұраныс", "Мәнді тырнақшаға алу", "Мәнді кіші әріпке айналдыру"], 1)
            ]),
            new TestSeed("SQL: сұрыптау, JOIN және GROUP BY", "ORDER BY, JOIN, GROUP BY және HAVING бойынша 5 сұрақ.",
            [
                new QuestionSeed("ORDER BY score DESC нәтижені қалай сұрыптайды?", "DESC — кему ретімен (үлкеннен кішіге).", ["Өсу ретімен", "Кему ретімен", "Кездейсоқ", "Сұрыптамайды"], 1),
                new QuestionSeed("Сол жақ кестенің барлық жолын, оң жақта сәйкестік болмаса да қайтаратын JOIN қайсы?", "LEFT JOIN сол жақтың барлық жолын сақтап, сәйкестік жоқ жерге NULL қояды.", ["INNER JOIN", "LEFT JOIN", "CROSS JOIN", "SELF JOIN"], 1),
                new QuestionSeed("Топтарды агрегат нәтижесі бойынша сүзу үшін не қолданылады?", "HAVING топтаудан кейін, агрегаттық мәндер бойынша сүзеді.", ["WHERE", "HAVING", "ORDER BY", "LIMIT"], 1),
                QuestionSeed.TrueFalse("WHERE шарты GROUP BY топтауынан кейін орындалады.", "Жалған: WHERE топтауға дейін жолдарды сүзеді; топтаудан кейінгі сүзу — HAVING.", false),
                new QuestionSeed("Әр курстағы студенттер санын есептеу үшін қай функция мен топтау қажет?", "COUNT агрегаттық функциясы GROUP BY курс бойынша қолданылады.", ["SUM + ORDER BY", "COUNT + GROUP BY", "MAX + WHERE", "AVG + DISTINCT"], 1)
            ])
        ],
        new AssignmentSeed("SQL: оқу платформасының есеп сұраныстары",
            "students, courses, enrollments және test_attempts кестелері үшін CREATE TABLE скриптін (PK, FK, UNIQUE, CHECK шектеулерімен) және келесі сұраныстарды жазыңыз: әр курстағы студент саны; әр студенттің орташа тест пайызы; ешбір тест тапсырмаған студенттер; ең танымал 3 курс.",
            """
            1. Әр сұраныстың алдына -- түсініктеме арқылы ол қандай сұраққа жауап беретінін жазыңыз.
            2. Кемінде бір LEFT JOIN және бір GROUP BY ... HAVING қолданыңыз.
            3. Скриптті мәтін немесе код өрісіне қойыңыз, не repository сілтемесін беріңіз.
            Ескерту: SQL коды платформада орындалмайды.
            """)
    );
}
