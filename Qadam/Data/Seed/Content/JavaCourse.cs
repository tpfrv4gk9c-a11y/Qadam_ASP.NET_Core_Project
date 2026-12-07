using Qadam.Models.Common;

namespace Qadam.Data.Seed.Content;

public static class JavaCourse
{
    public static CourseSeed Seed { get; } = new(
        "Java бағдарламалау негіздері",
        "java-negizderi",
        "Java платформасы, типтер, басқару логикасы және объектіге бағытталған бағдарламалау негіздері.",
        """
        Java — JVM (Java Virtual Machine) арқылы әртүрлі операциялық жүйеде орындалатын, қатаң типтелген тіл.
        Курс JDK орнату және main әдісінен басталып, primitive типтер, шарттар, циклдер, әдістер және класс/объект ұғымдарын қамтиды.
        Мақсат — студент шағын консольдік бағдарламаны OOP қағидаларымен құра алатын деңгейге жетуі.
        """,
        CourseDifficulty.Beginner,
        [
            new TopicSeed("Java платформасы", "JDK, JVM, байт-код және Java-дағы негізгі типтер.",
            [
                new LessonSeed("JDK және main әдісі", ResourceType.TextLesson, """
                ## Түсіндірме
                Java коды екі кезеңде орындалады: javac компиляторы .java файлын байт-кодқа (.class) айналдырады, содан кейін JVM сол байт-кодты кез келген платформада орындайды. Бұл «бір рет жаз, барлық жерде орында» қағидасы деп аталады.

                JDK (Java Development Kit) — әзірлеушіге қажет құралдар жиынтығы (javac, java, кітапханалар). Әр Java бағдарламасында public static void main(String[] args) әдісі бар класс болуы керек, ал файл атауы public класс атауымен сәйкес келуі тиіс.

                ## Мысал
                ```java
                public class Hello {
                    public static void main(String[] args) {
                        System.out.println("Сәлем, Qadam!");
                    }
                }
                ```

                Терминалда: javac Hello.java, содан кейін java Hello.

                ## Қорытынды
                - JVM байт-кодты орындайды, сондықтан Java кроссплатформалы.
                - Файл атауы Hello.java болса, public класс та Hello деп аталуы керек.
                - System.out.println мәтінді шығарып, жаңа жолға өтеді.

                ## Практикалық жаттығу
                Өзіңіз туралы үш жол шығаратын AboutMe класын жазып, оны компиляциялаңыз. Класс атауын файл атауынан өзгеше етіп, компилятор қатесін оқыңыз.
                """),
                new LessonSeed("Primitive типтер және String", ResourceType.CodeExample, """
                ## Түсіндірме
                Java-да 8 primitive тип бар: byte, short, int, long, float, double, char, boolean. String — primitive емес, объектілік тип. Айнымалыны жариялағанда типті нақты көрсетеміз (Java 10-нан бастап жергілікті айнымалыға var қолдануға болады).

                Мәтінді салыстыру үшін == емес, equals() әдісін қолдану керек: == сілтемелерді салыстырады.

                ## Мысал
                ```java
                import java.util.Scanner;

                public class Types {
                    public static void main(String[] args) {
                        int lessons = 12;
                        double progress = 41.5;
                        char grade = 'A';
                        boolean finished = false;
                        String course = "Java негіздері";

                        Scanner in = new Scanner(System.in);
                        System.out.print("Атыңыз: ");
                        String name = in.nextLine();

                        System.out.println(name + " — " + course + ", прогресс: " + progress + "%");
                        System.out.println("admin".equals(name) ? "Әкімші" : "Студент");
                    }
                }
                ```

                ## Қорытынды
                - int үшін ауқым шамамен ±2.1 млрд; үлкен сандарға long қолданыңыз.
                - char бір тырнақшада ('A'), String қос тырнақшада ("A") жазылады.
                - String мәндерін equals() арқылы салыстырыңыз.

                ## Практикалық жаттығу
                Scanner арқылы тауар бағасы (double) мен санын (int) оқып, 12% ҚҚС қосылған жалпы соманы шығарыңыз.
                """)
            ]),
            new TopicSeed("Басқару логикасы", "if/else, switch және циклдер.",
            [
                new LessonSeed("Шарттар", ResourceType.TextLesson, """
                ## Түсіндірме
                Java-дағы if/else синтаксисі C++ тіліне ұқсас, бірақ шарт міндетті түрде boolean болуы керек: if (count) жазуға болмайды, if (count > 0) деп жазамыз. switch операторы int, char, String және enum мәндерімен жұмыс істейді. Java 14-тен бастап жебелі (->) switch өрнегі бар, ол break-сіз жазылады.

                ## Мысал
                ```java
                int score = 76;
                String result;
                if (score >= 90) {
                    result = "Өте жақсы";
                } else if (score >= 70) {
                    result = "Жақсы";
                } else {
                    result = "Қанағаттанарлық емес";
                }

                String day = "сенбі";
                String type = switch (day) {
                    case "сенбі", "жексенбі" -> "Демалыс";
                    default -> "Жұмыс күні";
                };
                System.out.println(result + ", " + type);
                ```

                ## Қорытынды
                - Java-да шарт тек boolean өрнек болады.
                - && және || қысқа тұйықталу (short-circuit) арқылы жұмыс істейді.
                - Жебелі switch өрнегі мән қайтарады және break қажет етпейді.

                ## Практикалық жаттығу
                Ай нөмірін (1–12) енгізіп, жыл мезгілін switch өрнегі арқылы шығарыңыз; 1–12 аралығынан тыс сан үшін қате хабарлама берілсін.
                """),
                new LessonSeed("Циклдер және массивтер", ResourceType.CodeExample, """
                ## Түсіндірме
                Java-да for, while, do-while және массивтер мен коллекцияларға арналған for-each циклдері бар. Массив — бір типтегі элементтердің бекітілген ұзындықтағы жиыны, оның ұзындығы array.length арқылы алынады.

                ## Мысал
                ```java
                int[] scores = {78, 92, 65, 88};
                int sum = 0;
                int max = scores[0];

                for (int s : scores) {          // for-each
                    sum += s;
                    if (s > max) max = s;
                }
                double avg = (double) sum / scores.length;
                System.out.printf("Орташа: %.2f, ең жоғары: %d%n", avg, max);

                for (int i = scores.length - 1; i >= 0; i--) {
                    System.out.print(scores[i] + " ");   // кері ретпен
                }
                ```

                (double) sum — бүтін бөлуден қашу үшін типті айқын түрлендіру.

                ## Қорытынды
                - Массив индексі 0-ден length - 1-ге дейін.
                - Шекарадан тыс индекс ArrayIndexOutOfBoundsException береді.
                - for-each элементтерді оқуға ыңғайлы, бірақ индекс бермейді.

                ## Практикалық жаттығу
                10 элементтен тұратын int массивін толтырып, ондағы жұп сандар санын және тақ сандар қосындысын есептеңіз.
                """)
            ]),
            new TopicSeed("OOP негіздері", "Әдістер, класс пен объект, инкапсуляция.",
            [
                new LessonSeed("Әдістер (methods)", ResourceType.TextLesson, """
                ## Түсіндірме
                Әдіс — класс ішіндегі функция. Оның қайтару типі, атауы және параметрлері болады. static әдіс объектісіз, класс атауы арқылы шақырылады; static емес әдіс нақты объектіге тиесілі.

                Java-да параметрлер әрқашан мәнмен беріледі: primitive көшіріледі, ал объект үшін сілтеменің көшірмесі беріледі. Бір атаулы, бірақ параметрлері әртүрлі әдістер жазу overloading деп аталады.

                ## Мысал
                ```java
                public class MathUtils {
                    static int max(int a, int b) {
                        return a > b ? a : b;
                    }

                    static double max(double a, double b) {   // overloading
                        return a > b ? a : b;
                    }

                    static boolean isEven(int n) {
                        return n % 2 == 0;
                    }

                    public static void main(String[] args) {
                        System.out.println(max(4, 9));
                        System.out.println(max(2.5, 1.5));
                        System.out.println(isEven(10));
                    }
                }
                ```

                ## Қорытынды
                - void әдіс мән қайтармайды.
                - Overloading — параметр тізімі әртүрлі бірдей атаулы әдістер.
                - Қысқа, бір міндетті әдістер кодты түсінікті етеді.

                ## Практикалық жаттығу
                factorial(int n) әдісін алдымен цикл арқылы, кейін рекурсия арқылы жазып, 1-ден 10-ға дейінгі факториалдарды шығарыңыз.
                """),
                new LessonSeed("Класс және объект", ResourceType.CodeExample, """
                ## Түсіндірме
                Класс өрістер (күй) мен әдістерді (мінез-құлық) сипаттайды; объект new арқылы құрылады. Инкапсуляция қағидасы бойынша өрістер private болады, оларға getter/setter немесе мағыналы әдістер арқылы қол жеткіземіз. this — ағымдағы объектіге сілтеме.

                ## Мысал
                ```java
                public class Course {
                    private final String title;
                    private int enrolled;
                    private final int capacity;

                    public Course(String title, int capacity) {
                        this.title = title;
                        this.capacity = capacity;
                    }

                    public boolean enroll() {
                        if (enrolled >= capacity) return false;
                        enrolled++;
                        return true;
                    }

                    public String getTitle() { return title; }
                    public int getEnrolled() { return enrolled; }
                }

                // Пайдалану:
                Course java = new Course("Java", 2);
                java.enroll();
                java.enroll();
                System.out.println(java.enroll());      // false — орын жоқ
                System.out.println(java.getEnrolled()); // 2
                ```

                ## Қорытынды
                - final өріс бір рет қана меншіктеледі.
                - Конструктор объектінің дұрыс бастапқы күйін қамтамасыз етеді.
                - Бизнес-ереже (capacity) класс ішінде тексеріледі — бұл инкапсуляция.

                ## Практикалық жаттығу
                Book класын жазыңыз: title, author, available өрістері және borrow(), giveBack() әдістері болсын. Бір кітапты екі рет қатар алуға болмасын.
                """)
            ])
        ],
        [
            new TestSeed("Java: платформа, типтер және шарттар", "JVM, типтер, String және шарттар бойынша 5 сұрақ.",
            [
                new QuestionSeed("javac компиляторы .java файлын неге айналдырады?", "javac байт-код (.class) жасайды, оны JVM орындайды.", ["Машиналық кодқа (.exe)", "Байт-кодқа (.class)", "JavaScript кодына", "HTML құжатына"], 1),
                new QuestionSeed("Java бағдарламасының кіру нүктесі қайсы?", "JVM дәл осы сигнатурадағы main әдісін іздейді.", ["public void start()", "public static void main(String[] args)", "static int run()", "void init(String args)"], 1),
                QuestionSeed.TrueFalse("Java-да String мәндерін мазмұны бойынша салыстыру үшін == операторы қолданылады.", "Жалған: == сілтемелерді салыстырады, мазмұнды салыстыру үшін equals() қолданылады.", false),
                new QuestionSeed("Бір таңбаны сақтауға арналған primitive тип қайсы?", "char бір Unicode таңбасын сақтайды және бір тырнақшада жазылады.", ["String", "char", "byte", "boolean"], 1),
                new QuestionSeed("Java-да if (count) жазбасы (count — int) неге қате?", "Java-да шарт тек boolean типті болуы керек; int автоматты түрде boolean-ға айналмайды.", ["count жарияланбаған", "Шарт boolean болуы керек", "if жақшасыз жазылады", "Қате емес"], 1)
            ]),
            new TestSeed("Java: циклдер, әдістер және OOP", "Массивтер, циклдер, әдістер және класстар бойынша 5 сұрақ.",
            [
                new QuestionSeed("int[] a = new int[5]; массивіндегі соңғы элементтің индексі қандай?", "Индекс 0-ден басталады: соңғысы length - 1 = 4.", ["5", "4", "6", "0"], 1),
                new QuestionSeed("Массивтің ұзындығын қалай алуға болады?", "Массивтерде length — өріс (жақшасыз).", ["a.size()", "a.length()", "a.length", "len(a)"], 2),
                new QuestionSeed("Бір атаулы, бірақ параметрлері әртүрлі әдістер жазу қалай аталады?", "Бұл overloading (әдісті шамадан тыс жүктеу) деп аталады.", ["Overriding", "Overloading", "Inheritance", "Casting"], 1),
                QuestionSeed.TrueFalse("static әдісті шақыру үшін алдымен класс объектісін құру міндетті.", "Жалған: static әдіс класс атауы арқылы объектісіз шақырылады.", false),
                new QuestionSeed("Өрістерді private етіп, оларға әдістер арқылы қол жеткізу OOP-тың қай қағидасы?", "Бұл инкапсуляция — объект күйін сырттан бақылаусыз өзгертуден қорғау.", ["Полиморфизм", "Мұрагерлік", "Инкапсуляция", "Абстракция"], 2)
            ])
        ],
        new AssignmentSeed("Java: кітапхана есебі (OOP)",
            "Book және Library класстарын жазыңыз. Library кітаптарды массивте немесе ArrayList-те сақтап, кітап қосу, атауы бойынша іздеу, кітапты беру және қайтару әрекеттерін қолдасын. Берілген кітапты қайта беруге болмайтынын тексеріңіз.",
            """
            1. Өрістер private болсын, қажетті getter әдістерін жазыңыз.
            2. main әдісінде кемінде 3 кітаппен барлық әрекеттерді көрсетіңіз.
            3. Кодты және қысқаша UML сипаттамасын (класстар мен әдістер тізімі) мәтін ретінде жіберіңіз.
            Ескерту: код платформада орындалмайды, оны оқытушы тексереді.
            """)
    );
}
