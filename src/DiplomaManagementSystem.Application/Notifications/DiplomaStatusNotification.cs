using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Notifications;

public enum DiplomaStatusNotificationKind
{
    SupervisorSelected,
    SupervisorConfirmed,
    SupervisorRejected,
    TopicSubmitted,
    TopicApprovedBySupervisor,
    TopicRejectedBySupervisor,
    TopicApprovedByHead,
    TopicRejectedByHead,
    ReviewerAssigned,
    SupervisorOverridden,
    WorkReadyDeclared,
    AdmissionCheckpointCompleted,
    DiplomaAdmitted,
    DefenceDateRequested,
    AdmissionCorrectionSubmitted,
}

public sealed record DiplomaStatusNotification(
    DiplomaStatusNotificationKind Kind,
    Guid DiplomaId,
    Guid DefenceSessionId,
    Guid StudentId,
    Guid? SupervisorId = null,
    Guid? ReviewerId = null,
    Guid? PreviousSupervisorId = null,
    string? TopicTitle = null,
    string? Detail = null,
    AdmissionStep? AdmissionStep = null,
    bool? CheckpointPassed = null,
    bool ReviewerAssigned = false);
