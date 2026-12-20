using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;

namespace DiplomaManagementSystem.Domain.Tests.Services;

public sealed class UnifiedAdmissionStatusTests
{
    [Fact]
    public void RecordAttempt_RejectedThenCorrected_PreservesHistoryAndBlocksPrematureReview()
    {
        AdmissionWorkflowService workflow = new();
        Diploma diploma = new() { LifecycleStatus = DiplomaLifecycleStatus.AwaitingSupervisorFeedback };
        List<DiplomaAdmissionStepAttempt> history = [];
        Guid reviewer = Guid.NewGuid();

        DiplomaAdmissionStepAttempt rejected = workflow.RecordAttempt(diploma, AdmissionStep.SupervisorFeedback,
            history, reviewer, CheckpointOutcome.NotApproved, "Потрібні правки");
        Assert.Equal(DiplomaLifecycleStatus.SupervisorFeedbackCorrection, diploma.LifecycleStatus);
        Assert.Throws<DomainException>(() => workflow.RecordAttempt(diploma, AdmissionStep.SupervisorFeedback,
            history, reviewer, CheckpointOutcome.Approved, null));
        Assert.Single(history);
        Assert.Equal(DiplomaLifecycleStatus.SupervisorFeedbackCorrection, diploma.LifecycleStatus);

        diploma.LifecycleStatus = DiplomaLifecycleStatus.AwaitingSupervisorFeedback;
        DiplomaAdmissionStepAttempt approved = workflow.RecordAttempt(diploma, AdmissionStep.SupervisorFeedback,
            history, reviewer, CheckpointOutcome.Approved, null);
        Assert.Equal(DiplomaLifecycleStatus.AwaitingFormattingReview, diploma.LifecycleStatus);
        Assert.Equal(2, approved.AttemptNumber);
        Assert.Equal(reviewer, rejected.RecordedById);
        Assert.Equal("Потрібні правки", rejected.Comment);
        Assert.Equal(CheckpointOutcome.NotApproved, rejected.Outcome);
        Assert.True(approved.RecordedAt >= rejected.RecordedAt);
        Assert.Equal(2, history.Count);
    }

    [Fact]
    public void RecordAttempt_WrongStep_DoesNotChangeStatusOrHistory()
    {
        Diploma diploma = new() { LifecycleStatus = DiplomaLifecycleStatus.AwaitingFormattingReview };
        List<DiplomaAdmissionStepAttempt> history = [];
        Assert.Throws<DomainException>(() => new AdmissionWorkflowService().RecordAttempt(diploma,
            AdmissionStep.SupervisorFeedback, history, Guid.NewGuid(), CheckpointOutcome.Approved, null));
        Assert.Equal(DiplomaLifecycleStatus.AwaitingFormattingReview, diploma.LifecycleStatus);
        Assert.Empty(history);
    }
}
