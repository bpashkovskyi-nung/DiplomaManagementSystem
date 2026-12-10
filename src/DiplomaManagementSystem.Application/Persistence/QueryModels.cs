using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Persistence;

public sealed record StudentDisplayInfo(string FullName, string GroupName, Guid? StudyGroupId = null);

public sealed record DefenceSessionSummary(
    Guid Id,
    int Year,
    DefenceSessionType Type,
    int? Semester);

public sealed record DiplomaDashboardState(
    DiplomaLifecycleStatus LifecycleStatus,
    AdmissionStep? CurrentAdmissionStep,
    SupervisorAssignmentStatus SupervisorAssignmentStatus,
    Guid? SupervisorId,
    ReviewAssignmentStatus ReviewAssignmentStatus,
    TopicVersionStatus? LatestTopicStatus,
    bool AwaitingAdmissionCorrection = false);

public sealed record UserOption(Guid Id, string FullName, string Email);

public sealed record StudyGroupOption(Guid Id, string Name, int? Course = null);

public sealed record SecretarySessionRow(
    Guid Id,
    int Year,
    DefenceSessionType Type,
    int? Semester);

public sealed record StudentStorageContext(
    Guid StudentId,
    Guid StudyGroupId,
    string StudyGroupName,
    string StudentFullName);
