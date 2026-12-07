namespace Qadam.Services.Interfaces;

public interface IProgressService
{
    Task<bool> CompleteResourceAsync(int resourceId, string studentId, CancellationToken cancellationToken = default);
    Task<decimal> GetCourseProgressAsync(int courseId, string studentId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<int, decimal>> GetCoursesProgressAsync(IReadOnlyCollection<int> courseIds, string studentId, CancellationToken cancellationToken = default);
}
