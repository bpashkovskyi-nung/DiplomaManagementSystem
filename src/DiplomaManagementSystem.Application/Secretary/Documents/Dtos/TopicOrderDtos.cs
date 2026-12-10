using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Secretary.Documents.Dtos;

public sealed record TopicOrderFormDto(
    Guid SessionId,
    string SessionLabel,
    IReadOnlyList<TopicOrderStudyGroupOptionDto> StudyGroups,
    int DefaultYear);

public sealed record TopicOrderStudyGroupOptionDto(
    Guid Id,
    string Name,
    int? Course);

public sealed record TopicOrderGenerateRequestDto(
    Guid SessionId,
    string? OrderNumber,
    int? Year,
    IReadOnlyList<Guid> StudyGroupIds);

public sealed record TopicOrderStudentRowDto(
    string StudentFullName,
    string TopicTitle,
    string SupervisorLine,
    string ReviewerLine);

public sealed record TopicOrderReviewerRowDto(
    string ReviewerLine,
    int AssignmentCount);

public sealed record TopicOrderDepartmentInfoDto(
    string SpecialtyCode,
    string SpecialtyName,
    string FacultyName,
    string StudyForm,
    string DepartmentName,
    string EducationalProgram = "",
    string FacultyGenitiveName = "",
    string DepartmentGenitiveName = "",
    string DepartmentShortName = "");

public sealed record TopicOrderDocumentDto(
    string OrderNumber,
    int? Year,
    string SessionLevelPhrase,
    string GroupsPhrase,
    string CoursePhrase,
    TopicOrderDepartmentInfoDto DepartmentInfo,
    IReadOnlyList<TopicOrderStudentRowDto> Students,
    IReadOnlyList<TopicOrderReviewerRowDto> Reviewers,
    string? FormattingReviewerLine,
    string? DepartmentHeadLine,
    IReadOnlyList<string> Warnings,
    DefenceSessionType SessionType = DefenceSessionType.Bachelor,
    string WorkPhrase = "",
    string? SecretaryLine = null);

public sealed record TopicOrderPreviewDto(
    TopicOrderDocumentDto Document,
    bool CanGenerate);
