using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Domain.Tests;

public sealed class AdmissionStatusMappingTests
{
    [Theory]
    [InlineData(AdmissionStep.SupervisorFeedback, DiplomaLifecycleStatus.AwaitingSupervisorFeedback, DiplomaLifecycleStatus.SupervisorFeedbackCorrection)]
    [InlineData(AdmissionStep.FormattingReview, DiplomaLifecycleStatus.AwaitingFormattingReview, DiplomaLifecycleStatus.FormattingReviewCorrection)]
    [InlineData(AdmissionStep.AntiPlagiarismClearance, DiplomaLifecycleStatus.AwaitingAntiPlagiarismClearance, DiplomaLifecycleStatus.AntiPlagiarismClearanceCorrection)]
    [InlineData(AdmissionStep.ReviewerAssignment, DiplomaLifecycleStatus.AwaitingReviewerAssignment, DiplomaLifecycleStatus.ReviewerAssignmentCorrection)]
    [InlineData(AdmissionStep.ExternalReview, DiplomaLifecycleStatus.AwaitingExternalReview, DiplomaLifecycleStatus.ExternalReviewCorrection)]
    public void ToStatus_EachStep_PreservesStepAndCorrection(AdmissionStep step, DiplomaLifecycleStatus pending, DiplomaLifecycleStatus correction)
    {
        Assert.Equal(pending, AdmissionStatusMapping.ToStatus(step));
        Assert.Equal(correction, AdmissionStatusMapping.ToStatus(step, true));
        Assert.Equal(step, AdmissionStatusMapping.GetStep(pending));
        Assert.Equal(step, AdmissionStatusMapping.GetStep(correction));
        Assert.False(AdmissionStatusMapping.IsCorrection(pending));
        Assert.True(AdmissionStatusMapping.IsCorrection(correction));
    }

    [Theory]
    [InlineData(DiplomaLifecycleStatus.AwaitingSupervisor)]
    [InlineData(DiplomaLifecycleStatus.WorkInProgressByStudent)]
    [InlineData(DiplomaLifecycleStatus.ReadyForAdmission)]
    [InlineData(DiplomaLifecycleStatus.Admitted)]
    public void GetStep_OutsideAdmissionReview_HasNoStep(DiplomaLifecycleStatus status)
    {
        Assert.Null(AdmissionStatusMapping.GetStep(status));
        Assert.False(AdmissionStatusMapping.IsCorrection(status));
    }
}
