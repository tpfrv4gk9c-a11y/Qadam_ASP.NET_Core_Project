using Qadam.Models.Assessment;

namespace Qadam.Services.Interfaces;

public interface ITestService
{
    /// <summary>Жарияланған тестке attempt бастайды (немесе мерзімі өтпеген белсенді attempt-ті қайтарады) және сұрақтар snapshot-ын сақтайды.</summary>
    Task<TestAttempt> StartAsync(int testId, string studentId, CancellationToken cancellationToken = default);

    /// <summary>Жауаптарды snapshot бойынша серверде бағалайды. Қайталанған/параллель submit бір ғана нәтиже береді.</summary>
    Task<TestAttempt> SubmitAsync(Guid attemptId, string studentId, IReadOnlyDictionary<int, int?> answers, CancellationToken cancellationToken = default);
}
