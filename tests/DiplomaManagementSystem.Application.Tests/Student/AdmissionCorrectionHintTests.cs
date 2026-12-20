using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class AdmissionCorrectionHintTests
{
    [Theory]
    [InlineData(AdmissionStep.SupervisorFeedback, WorkflowAudience.Student, "керівник перевірить")]
    [InlineData(AdmissionStep.FormattingReview, WorkflowAudience.Student, "нормоконтролер перевірить")]
    [InlineData(AdmissionStep.AntiPlagiarismClearance, WorkflowAudience.Student, "відповідальний за антиплагіат перевірить")]
    [InlineData(AdmissionStep.ExternalReview, WorkflowAudience.Student, "рецензент перевірить")]
    [InlineData(AdmissionStep.SupervisorFeedback, WorkflowAudience.Secretary, "керівник перевірить")]
    [InlineData(AdmissionStep.FormattingReview, WorkflowAudience.Secretary, "нормоконтролер перевірить")]
    [InlineData(AdmissionStep.AntiPlagiarismClearance, WorkflowAudience.Secretary, "відповідальний за антиплагіат перевірить")]
    [InlineData(AdmissionStep.ExternalReview, WorkflowAudience.Secretary, "рецензент перевірить")]
    public void Build_AwaitingCorrection_ExplainsWhoRechecks(AdmissionStep step, WorkflowAudience audience, string expected)
    {
        AdmissionStep[] order =
        [
            AdmissionStep.SupervisorFeedback, AdmissionStep.FormattingReview,
            AdmissionStep.AntiPlagiarismClearance, AdmissionStep.ExternalReview,
        ];
        Diploma diploma = new()
        {
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned,
            LifecycleStatus = AdmissionStatusMapping.ToStatus(step, true),
            TopicVersions = [new() { VersionNumber = 1, Status = TopicVersionStatus.Approved }],
            AdmissionStepAttempts = order.TakeWhile(item => item != step)
                .Select(item => new DiplomaAdmissionStepAttempt { Step = item, AttemptNumber = 1, Outcome = CheckpointOutcome.Approved })
                .Append(new DiplomaAdmissionStepAttempt { Step = step, AttemptNumber = 1, Outcome = CheckpointOutcome.NotApproved })
                .ToList(),
        };

        StudentWorkflowProgressDto progress = StudentWorkflowProgressBuilder.Build(diploma, true, audience);

        Assert.Contains(expected, progress.CurrentStepHint!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Очікує виправлення", Assert.Single(progress.Steps.Where(item => item.State == StudentWorkflowStepState.Current)).Status?.BadgeText);
    }
}
