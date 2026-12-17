
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Student;

namespace DiplomaManagementSystem.Application.Employee.Dtos;

public sealed record EmployeeHomeDto(IReadOnlyList<EmployeeRoleCardDto> Roles);

public sealed record DepartmentDiplomaTimelineDto(
    Guid Id,
    Guid DefenceSessionId,
    string StudentFullName,
    string StudentEmail,
    string StudyGroupName,
    string SessionLabel,
    IReadOnlyList<StudentTimelineEventDto> Timeline,
    StudentWorkflowProgressDto WorkflowProgress)
{
    public DiplomaDocumentsBundleDto? Documents { get; init; }

    public bool CanUploadSupervisorFeedback { get; init; }

    public bool CanUploadExternalReview { get; init; }
}

public sealed record EmployeeRoleCardDto(
    string RoleKey,
    string RoleDisplay,
    int PendingCount,
    string Controller,
    string Action,
    bool CountsStudents = false);

public sealed record PendingStudentDto(
    Guid DiplomaId,
    string StudentFullName,
    string StudyGroupName,
    DateTimeOffset RequestedAt,
    int ConfirmedInGroup = 0,
    int? MaxStudentsInGroup = null);

public sealed record TopicReviewItemDto(
    Guid VersionId,
    Guid DiplomaId,
    string StudentFullName,
    string? SupervisorFullName,
    string Title,
    int VersionNumber,
    DateTimeOffset SubmittedAt);

public sealed record SupervisorActionDto(Guid DiplomaId, string? Comment);

public sealed record SupervisorDiplomaListPageDto(
    IReadOnlyList<DiplomaListItemDto> Items,
    DiplomaListFilterDto Filter,
    IReadOnlyList<StudyGroupFilterOptionDto> StudyGroups)
{
    public IReadOnlyList<DiplomaPersonOptionDto> Supervisors { get; init; } = [];
    public IReadOnlyList<DiplomaPersonOptionDto> Reviewers { get; init; } = [];
}

public sealed record ReviewerDiplomaListPageDto(
    IReadOnlyList<DiplomaListItemDto> Items,
    DiplomaListFilterDto Filter,
    IReadOnlyList<StudyGroupFilterOptionDto> StudyGroups)
{
    public IReadOnlyList<DiplomaPersonOptionDto> Supervisors { get; init; } = [];
    public IReadOnlyList<DiplomaPersonOptionDto> Reviewers { get; init; } = [];
}

public sealed record ApproveTopicDto(Guid VersionId, string? Comment);

public sealed record SubmitTopicForStudentDto(Guid DiplomaId, string Title);

public sealed record ReviewTopicDto(Guid VersionId, string? RejectionReason);
