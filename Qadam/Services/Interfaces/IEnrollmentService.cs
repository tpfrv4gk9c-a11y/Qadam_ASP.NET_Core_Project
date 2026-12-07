namespace Qadam.Services.Interfaces;

public interface IEnrollmentService
{
    /// <summary>Студентті жарияланған курсқа тіркейді. Жаңа тіркелу болса true, бұрын тіркелген болса false.</summary>
    Task<bool> EnrollAsync(int courseId, string studentId, CancellationToken cancellationToken = default);
}
