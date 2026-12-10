namespace DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Dtos;

public sealed record EmployeeWorkloadLimitGroupDto(
    Guid StudyGroupId,
    string Name);

public sealed record EmployeeWorkloadLimitCellDto(
    Guid StudyGroupId,
    int? MaxSupervisorStudents,
    int? MaxReviewerStudents,
    int ConfirmedSupervisorCount,
    int ReviewerAssignmentCount);

public sealed record EmployeeWorkloadLimitRowDto(
    Guid EmployeeId,
    string FullName,
    string Email,
    IReadOnlyList<EmployeeWorkloadLimitCellDto> Cells);

public sealed record EmployeeWorkloadLimitsPageDto(
    Guid DefenceSessionId,
    string SessionLabel,
    IReadOnlyList<EmployeeWorkloadLimitGroupDto> Groups,
    IReadOnlyList<EmployeeWorkloadLimitRowDto> Rows);

public sealed record SetEmployeeWorkloadLimitDto(
    Guid DefenceSessionId,
    Guid StudyGroupId,
    Guid EmployeeId,
    int? MaxSupervisorStudents,
    int? MaxReviewerStudents);

public sealed record SetEmployeeWorkloadLimitItemDto(
    Guid StudyGroupId,
    Guid EmployeeId,
    int MaxSupervisorStudents,
    int MaxReviewerStudents);

public sealed record SetEmployeeWorkloadLimitsBatchDto(
    Guid DefenceSessionId,
    IReadOnlyList<SetEmployeeWorkloadLimitItemDto> Items);
