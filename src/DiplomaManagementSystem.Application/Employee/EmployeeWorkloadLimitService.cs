using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.ReadModels;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Employee;

internal sealed class EmployeeWorkloadLimitService(IEmployeeWorkloadLimitQueries queries) : IEmployeeWorkloadLimitService
{
    public async Task EnsureCanAssignSupervisorAsync(
        Guid supervisorId,
        Guid diplomaId,
        CancellationToken cancellationToken = default)
    {
        Guid studyGroupId = await RequireStudyGroupIdAsync(diplomaId, cancellationToken);

        int? limit = await queries.GetSupervisorLimitAsync(studyGroupId, supervisorId, cancellationToken);
        if (!limit.HasValue)
        {
            return;
        }

        int currentCount = await queries.CountConfirmedSupervisorStudentsAsync(
            studyGroupId,
            supervisorId,
            diplomaId,
            cancellationToken);

        EmployeeWorkloadLimitPolicy.EnsureCanTakeSupervisorSlot(currentCount, limit);
    }

    public async Task EnsureStudentCanRequestSupervisorAsync(
        Guid supervisorId,
        Guid diplomaId,
        CancellationToken cancellationToken = default)
    {
        Guid studyGroupId = await RequireStudyGroupIdAsync(diplomaId, cancellationToken);

        if (!await CanStudentRequestSupervisorAsync(
                studyGroupId,
                supervisorId,
                diplomaId,
                cancellationToken))
        {
            throw new DomainException(EmployeeWorkloadLimitMessages.SupervisorNotAvailableForStudent);
        }
    }

    public async Task<bool> CanStudentRequestSupervisorAsync(
        Guid studyGroupId,
        Guid supervisorId,
        Guid? excludeDiplomaId = null,
        CancellationToken cancellationToken = default)
    {
        int? limit = await queries.GetSupervisorLimitAsync(studyGroupId, supervisorId, cancellationToken);
        if (!limit.HasValue || limit.Value <= 0)
        {
            return false;
        }

        int currentCount = await queries.CountConfirmedSupervisorStudentsAsync(
            studyGroupId,
            supervisorId,
            excludeDiplomaId,
            cancellationToken);

        return currentCount < limit.Value;
    }

    public async Task EnsureCanAssignReviewerAsync(
        Guid reviewerId,
        Guid diplomaId,
        CancellationToken cancellationToken = default)
    {
        Guid studyGroupId = await RequireStudyGroupIdAsync(diplomaId, cancellationToken);

        int? limit = await queries.GetReviewerLimitAsync(studyGroupId, reviewerId, cancellationToken);
        if (!limit.HasValue || limit.Value <= 0)
        {
            throw new DomainException(EmployeeWorkloadLimitMessages.ReviewerLimitNotSet);
        }

        int currentCount = await queries.CountReviewerAssignmentsAsync(
            studyGroupId,
            reviewerId,
            diplomaId,
            cancellationToken);

        EmployeeWorkloadLimitPolicy.EnsureCanTakeReviewerSlot(currentCount, limit);
    }

    public async Task<IReadOnlyList<ReviewerAssignmentOptionDto>> ListReviewerOptionsAsync(
        Guid diplomaId,
        Guid? currentReviewerId,
        IReadOnlyList<PersonOptionDto> employees,
        CancellationToken cancellationToken = default)
    {
        Guid? studyGroupId = await queries.GetStudyGroupIdForDiplomaAsync(diplomaId, cancellationToken);
        if (studyGroupId is null)
        {
            return [];
        }

        IReadOnlyDictionary<Guid, ReviewerGroupLoad> loads = await queries.GetReviewerLoadsForGroupAsync(
            studyGroupId.Value,
            cancellationToken);

        List<ReviewerAssignmentOptionDto> options = [];
        foreach (PersonOptionDto employee in employees)
        {
            loads.TryGetValue(employee.Id, out ReviewerGroupLoad? load);
            int assigned = load?.AssignedCount ?? 0;
            int max = load?.MaxStudents ?? 0;
            bool isCurrent = currentReviewerId == employee.Id;
            bool hasFreeSlot = max > 0 && assigned < max;
            if (!hasFreeSlot && !isCurrent)
            {
                continue;
            }

            options.Add(new ReviewerAssignmentOptionDto(
                employee.Id,
                employee.FullName,
                employee.Email,
                assigned,
                max));
        }

        return options
            .OrderBy(option => option.FullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<bool> IsSupervisorLimitFullAsync(
        Guid studyGroupId,
        Guid supervisorId,
        CancellationToken cancellationToken = default)
    {
        int? limit = await queries.GetSupervisorLimitAsync(studyGroupId, supervisorId, cancellationToken);
        if (!limit.HasValue)
        {
            return false;
        }

        int currentCount = await queries.CountConfirmedSupervisorStudentsAsync(
            studyGroupId,
            supervisorId,
            excludeDiplomaId: null,
            cancellationToken);

        return currentCount >= limit.Value;
    }

    public Task<Guid?> GetStudyGroupIdForDiplomaAsync(
        Guid diplomaId,
        CancellationToken cancellationToken = default) =>
        queries.GetStudyGroupIdForDiplomaAsync(diplomaId, cancellationToken);

    public async Task<(int ConfirmedCount, int? MaxStudents)> GetSupervisorCapacityAsync(
        Guid studyGroupId,
        Guid supervisorId,
        CancellationToken cancellationToken = default)
    {
        int? maxStudents = await queries.GetSupervisorLimitAsync(
            studyGroupId,
            supervisorId,
            cancellationToken);
        int confirmedCount = await queries.CountConfirmedSupervisorStudentsAsync(
            studyGroupId,
            supervisorId,
            excludeDiplomaId: null,
            cancellationToken);

        return (confirmedCount, maxStudents);
    }

    private async Task<Guid> RequireStudyGroupIdAsync(Guid diplomaId, CancellationToken cancellationToken)
    {
        Guid? studyGroupId = await queries.GetStudyGroupIdForDiplomaAsync(diplomaId, cancellationToken);
        if (studyGroupId is null)
        {
            throw new DomainException(EmployeeWorkloadLimitMessages.StudentStudyGroupRequired);
        }

        return studyGroupId.Value;
    }
}
