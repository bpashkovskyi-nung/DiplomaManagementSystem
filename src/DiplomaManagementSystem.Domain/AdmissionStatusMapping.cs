using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Domain;

public static class AdmissionStatusMapping
{
    public static DiplomaLifecycleStatus ToStatus(AdmissionStep step, bool correction = false) => (step, correction) switch
    {
        (AdmissionStep.SupervisorFeedback, false) => DiplomaLifecycleStatus.AwaitingSupervisorFeedback,
        (AdmissionStep.FormattingReview, false) => DiplomaLifecycleStatus.AwaitingFormattingReview,
        (AdmissionStep.AntiPlagiarismClearance, false) => DiplomaLifecycleStatus.AwaitingAntiPlagiarismClearance,
        (AdmissionStep.ReviewerAssignment, false) => DiplomaLifecycleStatus.AwaitingReviewerAssignment,
        (AdmissionStep.ExternalReview, false) => DiplomaLifecycleStatus.AwaitingExternalReview,
        (AdmissionStep.SupervisorFeedback, true) => DiplomaLifecycleStatus.SupervisorFeedbackCorrection,
        (AdmissionStep.FormattingReview, true) => DiplomaLifecycleStatus.FormattingReviewCorrection,
        (AdmissionStep.AntiPlagiarismClearance, true) => DiplomaLifecycleStatus.AntiPlagiarismClearanceCorrection,
        (AdmissionStep.ReviewerAssignment, true) => DiplomaLifecycleStatus.ReviewerAssignmentCorrection,
        (AdmissionStep.ExternalReview, true) => DiplomaLifecycleStatus.ExternalReviewCorrection,
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    public static AdmissionStep? GetStep(DiplomaLifecycleStatus status) => status switch
    {
        DiplomaLifecycleStatus.AwaitingSupervisorFeedback or DiplomaLifecycleStatus.SupervisorFeedbackCorrection
            => AdmissionStep.SupervisorFeedback,
        DiplomaLifecycleStatus.AwaitingFormattingReview or DiplomaLifecycleStatus.FormattingReviewCorrection
            => AdmissionStep.FormattingReview,
        DiplomaLifecycleStatus.AwaitingAntiPlagiarismClearance or DiplomaLifecycleStatus.AntiPlagiarismClearanceCorrection
            => AdmissionStep.AntiPlagiarismClearance,
        DiplomaLifecycleStatus.AwaitingReviewerAssignment or DiplomaLifecycleStatus.ReviewerAssignmentCorrection
            => AdmissionStep.ReviewerAssignment,
        DiplomaLifecycleStatus.AwaitingExternalReview or DiplomaLifecycleStatus.ExternalReviewCorrection
            => AdmissionStep.ExternalReview,
        _ => null,
    };

    public static bool IsCorrection(DiplomaLifecycleStatus status) =>
        status is >= DiplomaLifecycleStatus.SupervisorFeedbackCorrection
            and <= DiplomaLifecycleStatus.ExternalReviewCorrection;
}
