using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Domain.Tests;

public sealed class AdmissionStatusMappingTests
{
    [Theory]
    [InlineData(AdmissionStep.SupervisorFeedback, DiplomaLifecycleStatus.AwaitingSupervisorFeedback, DiplomaLifecycleStatus.SupervisorFeedbackCorrection)]
    [InlineData(AdmissionStep.FormattingReview, DiplomaLifecycleStatus.AwaitingFormattingReview, DiplomaLifecycleStatus.FormattingReviewCorrection)]
    [InlineData(AdmissionStep.AntiPlagiarismClearance, DiplomaLifecycleStatus.AwaitingAntiPlagiarismClearance, DiplomaLifecycleStatus.AntiPlagiarismClearanceCorrection)]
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

    [Fact]
    public void LifecycleStatus_Values_PreservePersistedNumbers()
    {
        Assert.Equal(Enumerable.Range(0, 16).Append(17), Enum.GetValues<DiplomaLifecycleStatus>().Select(value => (int)value));
        Assert.Equal(17, (int)DiplomaLifecycleStatus.ExternalReviewCorrection);
    }

    [Fact]
    public void ToStatus_ReviewerAssignmentCorrection_Throws()
    {
        Assert.Equal(DiplomaLifecycleStatus.AwaitingReviewerAssignment, AdmissionStatusMapping.ToStatus(AdmissionStep.ReviewerAssignment));
        Assert.False(AdmissionStatusMapping.IsCorrection(DiplomaLifecycleStatus.AwaitingReviewerAssignment));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdmissionStatusMapping.ToStatus(AdmissionStep.ReviewerAssignment, true));
        Assert.False(AdmissionStatusMapping.IsCorrection((DiplomaLifecycleStatus)16));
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
