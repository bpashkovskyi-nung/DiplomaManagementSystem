using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class StudentWorkflowTransitionTests
{
    [Theory]
    [InlineData(TopicVersionStatus.PendingHead, WorkflowAudience.Student, "Завідувач кафедри")]
    [InlineData(TopicVersionStatus.PendingHead, WorkflowAudience.Secretary, "Завідувач кафедри")]
    [InlineData(TopicVersionStatus.Rejected, WorkflowAudience.Student, "подайте нову версію")]
    [InlineData(TopicVersionStatus.Rejected, WorkflowAudience.Secretary, "Студент має подати нову версію")]
    public void Build_WhenLatestTopicNeedsAction_ShowsAudienceSpecificHint(
        TopicVersionStatus status, WorkflowAudience audience, string hint)
    {
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            TopicVersions =
            [
                new DiplomaTopicVersion { VersionNumber = 2, Title = "Нова тема", Status = status },
                new DiplomaTopicVersion { VersionNumber = 1, Title = "Попередня тема", Status = TopicVersionStatus.Rejected },
            ],
            AdmissionStepAttempts = [],
        };

        StudentWorkflowProgressDto progress = StudentWorkflowProgressBuilder.Build(diploma, true, audience);

        Assert.Equal(StudentWorkflowStepState.Current, progress.Steps[1].State);
        Assert.Equal("Нова тема", progress.Steps[1].Detail);
        Assert.Contains(hint, progress.CurrentStepHint, StringComparison.Ordinal);
        Assert.Equal(progress.CurrentStepHint, progress.Steps[1].NextActionHint);
    }

    [Theory]
    [InlineData(WorkflowAudience.Student, "Очікуйте призначення", "Сесія заархівована")]
    [InlineData(WorkflowAudience.Secretary, "Призначте рецензента", "Сесія заархівована")]
    public void Build_WhenApprovedTopicHasNoReviewerInArchivedSession_ExplainsUnavailableActions(
        WorkflowAudience audience, string hint, string archived)
    {
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            ReviewAssignmentStatus = ReviewAssignmentStatus.NotAssigned,
            TopicVersions = [new DiplomaTopicVersion { VersionNumber = 1, Title = "Тема", Status = TopicVersionStatus.Approved }],
            AdmissionStepAttempts = [],
        };

        StudentWorkflowProgressDto progress = StudentWorkflowProgressBuilder.Build(diploma, false, audience);

        Assert.Equal("Призначення рецензента", progress.Steps[2].Title);
        Assert.Equal(StudentWorkflowStepState.Current, progress.Steps[2].State);
        Assert.Contains(hint, progress.CurrentStepHint, StringComparison.Ordinal);
        Assert.Contains(archived, progress.CurrentStepHint, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_WhenFinalAdmissionHasNoDate_ExplainsDateIsUnconfirmed()
    {
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            ReviewAssignmentStatus = ReviewAssignmentStatus.Completed,
            AdmissionStatus = DiplomaAdmissionStatus.Admitted,
            TopicVersions = [new DiplomaTopicVersion { VersionNumber = 1, Title = "Тема", Status = TopicVersionStatus.Approved }],
            AdmissionStepAttempts =
            [
                Passing(AdmissionStep.SupervisorFeedback),
                Passing(AdmissionStep.FormattingReview),
                Passing(AdmissionStep.AntiPlagiarismClearance),
                Passing(AdmissionStep.ExternalReview),
            ],
        };

        StudentWorkflowProgressDto progress = StudentWorkflowProgressBuilder.Build(diploma, true, WorkflowAudience.Secretary);

        Assert.Equal(100, progress.ProgressPercent);
        Assert.All(progress.Steps, step => Assert.Equal(StudentWorkflowStepState.Completed, step.State));
        Assert.Equal("Студента допущено до захисту. Фінальну дату ще не підтверджено.", progress.CurrentStepHint);
        Assert.Null(progress.Steps[7].NextActionHint);
    }

    [Theory]
    [InlineData(WorkflowAudience.Student, "Завантажте виправлену роботу")]
    [InlineData(WorkflowAudience.Secretary, "Студент має завантажити виправлену роботу")]
    public void Build_WhenFormattingRejected_ShowsCorrectionAndRecordedReason(WorkflowAudience audience, string hint)
    {
        Guid recorder = Guid.NewGuid();
        DateTimeOffset recordedAt = DateTimeOffset.Parse("2026-05-12T10:00:00Z");
        Diploma diploma = CreateReviewDiploma();
        diploma.LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.FormattingReview);
        diploma.LifecycleStatus = AdmissionStatusMapping.ToStatus(diploma.CurrentAdmissionStep!.Value, true);
        diploma.AdmissionStepAttempts =
        [
            Passing(AdmissionStep.SupervisorFeedback),
            new DiplomaAdmissionStepAttempt
            {
                Step = AdmissionStep.FormattingReview,
                AttemptNumber = 1,
                Outcome = CheckpointOutcome.NotApproved,
                Comment = "Виправити оформлення",
                RecordedById = recorder,
                RecordedAt = recordedAt,
            },
        ];

        StudentWorkflowProgressDto progress = StudentWorkflowProgressBuilder.Build(
            diploma, true, audience, new Dictionary<Guid, string> { [recorder] = "Нормоконтролер" });

        Assert.Equal(StudentWorkflowStepState.Current, progress.Steps[4].State);
        Assert.Contains(hint, progress.CurrentStepHint, StringComparison.Ordinal);
        StudentWorkflowStepStatusDto? status = progress.Steps[4].Status;
        Assert.NotNull(status);
        Assert.Equal("Очікує виправлення", status.BadgeText);
        Assert.Equal(CheckpointOutcome.NotApproved, status.Outcome);
        Assert.Equal("Виправити оформлення", status.Comment);
        Assert.Equal("Нормоконтролер", status.CompletedByName);
        Assert.Equal(recordedAt, status.CompletedAt);
    }

    [Fact]
    public void Build_WhenCorrectionPasses_ShowsSuccessfulAttemptAndAdvances()
    {
        Guid recorder = Guid.NewGuid();
        Diploma diploma = CreateReviewDiploma();
        diploma.LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.AntiPlagiarismClearance);
        diploma.AdmissionStepAttempts =
        [
            new DiplomaAdmissionStepAttempt
            {
                Step = AdmissionStep.FormattingReview,
                AttemptNumber = 1,
                Outcome = CheckpointOutcome.NotApproved,
                Comment = "Виправити оформлення",
            },
            new DiplomaAdmissionStepAttempt
            {
                Step = AdmissionStep.FormattingReview,
                AttemptNumber = 2,
                Outcome = CheckpointOutcome.Approved,
                RecordedById = recorder,
                IsSecretaryOverride = true,
            },
            Passing(AdmissionStep.SupervisorFeedback),
        ];

        StudentWorkflowProgressDto progress = StudentWorkflowProgressBuilder.Build(
            diploma, true, completedByNames: new Dictionary<Guid, string> { [recorder] = "Секретар" });

        Assert.Equal(StudentWorkflowStepState.Current, progress.Steps[5].State);
        StudentWorkflowStepStatusDto? status = progress.Steps[4].Status;
        Assert.NotNull(status);
        Assert.Equal("Виконано", status.BadgeText);
        Assert.Equal(CheckpointOutcome.Approved, status.Outcome);
        Assert.Equal("Секретар", status.CompletedByName);
        Assert.True(status.IsSecretaryOverride);
        Assert.Null(status.Comment);
    }

    [Fact]
    public void Build_WhenStudentAdmitted_IncludesConfirmedDefenceDate()
    {
        Diploma diploma = CreateReviewDiploma();
        diploma.AdmissionStatus = DiplomaAdmissionStatus.Admitted;
        DateOnly defenceDate = new(2026, 6, 15);
        diploma.DefenceDate = defenceDate;
        diploma.AdmissionStepAttempts =
        [
            Passing(AdmissionStep.SupervisorFeedback),
            Passing(AdmissionStep.FormattingReview),
            Passing(AdmissionStep.AntiPlagiarismClearance),
            Passing(AdmissionStep.ExternalReview),
        ];

        StudentWorkflowProgressDto progress = StudentWorkflowProgressBuilder.Build(diploma, true);

        Assert.Equal(100, progress.ProgressPercent);
        Assert.Contains("Ви допущені до захисту", progress.CurrentStepHint, StringComparison.Ordinal);
        Assert.Contains(defenceDate.ToString("d"), progress.CurrentStepHint, StringComparison.Ordinal);
        Assert.Equal(defenceDate.ToString("d"), progress.Steps[7].Detail);
    }

    private static Diploma CreateReviewDiploma() => new()
    {
        Id = Guid.NewGuid(),
        SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
        TopicVersions = [new DiplomaTopicVersion { VersionNumber = 1, Title = "Тема", Status = TopicVersionStatus.Approved }],
    };

    private static DiplomaAdmissionStepAttempt Passing(AdmissionStep step) =>
        new() { Step = step, AttemptNumber = 1, Outcome = CheckpointOutcome.Approved };
}
