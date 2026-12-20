namespace DiplomaManagementSystem.Domain.Enums;

public enum DiplomaLifecycleStatus
{
    AwaitingSupervisor = 0,
    SupervisorConfirmed = 1,
    TopicInReview = 2,
    TopicApproved = 3,
    WorkInProgressByStudent = 4,
    DocumentsInProgress = 5,
    ReadyForAdmission = 6,
    Admitted = 7,
    AwaitingSupervisorFeedback = 8,
    AwaitingFormattingReview = 9,
    AwaitingAntiPlagiarismClearance = 10,
    AwaitingReviewerAssignment = 11,
    AwaitingExternalReview = 12,
    SupervisorFeedbackCorrection = 13,
    FormattingReviewCorrection = 14,
    AntiPlagiarismClearanceCorrection = 15,
    ReviewerAssignmentCorrection = 16,
    ExternalReviewCorrection = 17,
}
