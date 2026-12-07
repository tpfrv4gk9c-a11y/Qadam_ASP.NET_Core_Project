using Qadam.Models.Common;

namespace Qadam.Data.Seed.Content;

public sealed record LessonSeed(string Title, ResourceType Type, string Content);
public sealed record TopicSeed(string Title, string Description, LessonSeed[] Lessons);
public sealed record QuestionSeed(string Text, string Explanation, string[] Options, int CorrectIndex, QuestionType Type = QuestionType.SingleChoice)
{
    public static QuestionSeed TrueFalse(string text, string explanation, bool isTrue) =>
        new(text, explanation, ["Дұрыс", "Жалған"], isTrue ? 0 : 1, QuestionType.TrueFalse);
}
public sealed record TestSeed(string Title, string Description, QuestionSeed[] Questions);
public sealed record AssignmentSeed(string Title, string Description, string Instructions, int MaxScore = 100);
public sealed record CourseSeed(string Title, string Slug, string Summary, string Description, CourseDifficulty Difficulty, TopicSeed[] Topics, TestSeed[] Tests, AssignmentSeed Assignment);

public static class SeedCatalog
{
    public static IReadOnlyList<CourseSeed> Courses { get; } =
    [
        CppCourse.Seed,
        PythonCourse.Seed,
        JavaCourse.Seed,
        SqlCourse.Seed,
        HtmlCssCourse.Seed,
        JavaScriptCourse.Seed
    ];
}
