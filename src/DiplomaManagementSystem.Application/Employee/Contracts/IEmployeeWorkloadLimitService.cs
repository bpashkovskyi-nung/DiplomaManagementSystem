namespace DiplomaManagementSystem.Application.Employee.Contracts;

public sealed record ReviewerAssignmentOptionDto(
    Guid EmployeeId,
    string FullName,
    string Email,
    int AssignedInGroup,
    int MaxInGroup);

public interface IEmployeeWorkloadLimitService
{
    Task EnsureCanAssignSupervisorAsync(
        Guid supervisorId,
        Guid diplomaId,
        CancellationToken cancellationToken = default);

    Task EnsureStudentCanRequestSupervisorAsync(
        Guid supervisorId,
        Guid diplomaId,
        CancellationToken cancellationToken = default);

    Task<bool> CanStudentRequestSupervisorAsync(
        Guid studyGroupId,
        Guid supervisorId,
        Guid? excludeDiplomaId = null,
        CancellationToken cancellationToken = default);

    Task EnsureCanAssignReviewerAsync(
        Guid reviewerId,
        Guid diplomaId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReviewerAssignmentOptionDto>> ListReviewerOptionsAsync(
        Guid diplomaId,
        Guid? currentReviewerId,
        IReadOnlyList<Application.ReadModels.PersonOptionDto> employees,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// True when a configured supervisor limit exists and confirmed count has reached it.
    /// Returns false when no limit is configured (no auto-reject).
    /// </summary>
    Task<bool> IsSupervisorLimitFullAsync(
        Guid studyGroupId,
        Guid supervisorId,
        CancellationToken cancellationToken = default);

    Task<Guid?> GetStudyGroupIdForDiplomaAsync(
        Guid diplomaId,
        CancellationToken cancellationToken = default);

    Task<(int ConfirmedCount, int? MaxStudents)> GetSupervisorCapacityAsync(
        Guid studyGroupId,
        Guid supervisorId,
        CancellationToken cancellationToken = default);
}
