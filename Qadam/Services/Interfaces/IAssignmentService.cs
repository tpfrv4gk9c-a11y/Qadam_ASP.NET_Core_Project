using Qadam.Models.Assessment;

namespace Qadam.Services.Interfaces;

public interface IAssignmentService
{
    Task<Submission> SubmitAsync(int assignmentId, string studentId, string? text, string? code, string? repositoryUrl, CancellationToken cancellationToken = default);
    Task<Submission> GradeAsync(int submissionId, string teacherId, int score, string? feedback, bool revisionRequired, CancellationToken cancellationToken = default);
}
