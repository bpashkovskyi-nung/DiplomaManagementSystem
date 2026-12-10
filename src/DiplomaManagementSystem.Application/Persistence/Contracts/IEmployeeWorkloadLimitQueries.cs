namespace DiplomaManagementSystem.Application.Persistence.Contracts;

public interface IEmployeeWorkloadLimitQueries
{
    Task<Guid?> GetStudyGroupIdForDiplomaAsync(
        Guid diplomaId,
        CancellationToken cancellationToken = default);

    Task<int?> GetSupervisorLimitAsync(
        Guid studyGroupId,
        Guid employeeId,
        CancellationToken cancellationToken = default);

    Task<int?> GetReviewerLimitAsync(
        Guid studyGroupId,
        Guid employeeId,
        CancellationToken cancellationToken = default);

    Task<int> CountConfirmedSupervisorStudentsAsync(
        Guid studyGroupId,
        Guid employeeId,
        Guid? excludeDiplomaId = null,
        CancellationToken cancellationToken = default);

    Task<int> CountReviewerAssignmentsAsync(
        Guid studyGroupId,
        Guid employeeId,
        Guid? excludeDiplomaId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, ReviewerGroupLoad>> GetReviewerLoadsForGroupAsync(
        Guid studyGroupId,
        CancellationToken cancellationToken = default);
}

public sealed record ReviewerGroupLoad(int AssignedCount, int? MaxStudents);
