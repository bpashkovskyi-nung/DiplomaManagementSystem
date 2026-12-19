using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests;

public sealed class SecretaryNextActionHintTests
{
    [Theory]
    [InlineData(AdmissionStep.SupervisorFeedback, false, "Керівник має зафіксувати готовність роботи.")]
    [InlineData(AdmissionStep.FormattingReview, false, "Нормоконтролер перевіряє оформлення роботи.")]
    [InlineData(AdmissionStep.AntiPlagiarismClearance, true, "Студент має завантажити виправлену роботу, після чого відповідальний за антиплагіат перевірить її знову.")]
    public void Build_SecretaryAtCheckpoint_ExplainsResponsibleActor(AdmissionStep step, bool correction, string expected)
    {
        Diploma diploma = new()
        {
            SupervisorId = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            LifecycleStatus = DiplomaLifecycleStatus.DocumentsInProgress,
            CurrentAdmissionStep = step,
            AwaitingAdmissionCorrection = correction,
            TopicVersions = [new DiplomaTopicVersion { Status = TopicVersionStatus.Approved }],
        };
        if (step != AdmissionStep.SupervisorFeedback)
        {
            diploma.AdmissionStepAttempts.Add(new DiplomaAdmissionStepAttempt
            {
                Step = AdmissionStep.SupervisorFeedback,
                Outcome = CheckpointOutcome.Approved,
            });
        }
        if (step == AdmissionStep.AntiPlagiarismClearance)
        {
            diploma.AdmissionStepAttempts.Add(new DiplomaAdmissionStepAttempt
            {
                Step = AdmissionStep.FormattingReview,
                Outcome = CheckpointOutcome.Approved,
            });
        }

        StudentWorkflowProgressDto progress = StudentWorkflowProgressBuilder.Build(diploma, true, WorkflowAudience.Secretary);

        Assert.Equal(expected, progress.CurrentStepHint);
    }
}
