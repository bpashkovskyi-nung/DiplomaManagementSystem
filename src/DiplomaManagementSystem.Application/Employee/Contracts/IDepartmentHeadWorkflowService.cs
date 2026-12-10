using DiplomaManagementSystem.Application.Employee.Dtos;

namespace DiplomaManagementSystem.Application.Employee.Contracts;

public interface IDepartmentHeadWorkflowService
{
    Task<IReadOnlyList<(Guid SessionId, string Label)>> ListSessionsAsync(
        Guid departmentHeadId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DepartmentHeadStudentOverviewDto>> GetStudentsOverviewAsync(
        Guid departmentHeadId,
        Guid? sessionId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TopicReviewItemDto>> GetPendingTopicsAsync(
        Guid departmentHeadId,
        CancellationToken cancellationToken = default);

    Task ApproveTopicAsync(
        Guid departmentHeadId,
        ApproveTopicDto request,
        CancellationToken cancellationToken = default);

    Task RejectTopicAsync(
        Guid departmentHeadId,
        ReviewTopicDto request,
        CancellationToken cancellationToken = default);
}
