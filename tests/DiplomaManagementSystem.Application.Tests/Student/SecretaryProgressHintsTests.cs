using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class SecretaryProgressHintsTests
{
    [Theory]
    [InlineData(TopicVersionStatus.PendingSupervisor, "Керівник розглядає тему студента.")]
    [InlineData(TopicVersionStatus.PendingHead, "Завідувач кафедри має затвердити тему. Керівник може змінити її до затвердження.")]
    [InlineData(TopicVersionStatus.Rejected, "Студент має подати нову версію теми.")]
    public void Build_SecretaryWithLatestTopic_IdentifiesResponsibleActor(TopicVersionStatus status, string expected)
    {
        Diploma diploma = new()
        {
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            TopicVersions =
            [
                new() { VersionNumber = 2, Status = status },
                new() { VersionNumber = 1, Status = TopicVersionStatus.Rejected },
            ],
        };

        StudentWorkflowProgressDto progress = StudentWorkflowProgressBuilder.Build(diploma, true, WorkflowAudience.Secretary);

        Assert.Equal(StudentWorkflowStepState.Current, progress.Steps[1].State);
        Assert.Equal(expected, progress.CurrentStepHint);
        Assert.Equal(expected, progress.Steps[1].NextActionHint);
    }

    [Fact]
    public void Build_SecretaryAdmittedWithoutDate_RequestsDateConfirmation()
    {
        Diploma diploma = new()
        {
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            AdmissionStatus = DiplomaAdmissionStatus.Admitted,
            ReviewAssignmentStatus = ReviewAssignmentStatus.Completed,
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.ExternalReview),
            TopicVersions = [new() { VersionNumber = 1, Status = TopicVersionStatus.Approved }],
            AdmissionStepAttempts =
            [
                new() { Step = AdmissionStep.SupervisorFeedback, AttemptNumber = 1, Outcome = CheckpointOutcome.Approved },
                new() { Step = AdmissionStep.FormattingReview, AttemptNumber = 1, Outcome = CheckpointOutcome.Approved },
                new() { Step = AdmissionStep.AntiPlagiarismClearance, AttemptNumber = 1, Outcome = CheckpointOutcome.Approved },
                new() { Step = AdmissionStep.ExternalReview, AttemptNumber = 1, Outcome = CheckpointOutcome.Approved },
            ],
        };

        StudentWorkflowProgressDto progress = StudentWorkflowProgressBuilder.Build(diploma, true, WorkflowAudience.Secretary);

        Assert.Equal(100, progress.ProgressPercent);
        Assert.Contains("Фінальну дату ще не підтверджено", progress.CurrentStepHint, StringComparison.Ordinal);
    }
}
