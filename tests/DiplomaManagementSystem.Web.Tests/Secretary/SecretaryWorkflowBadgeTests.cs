using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class SecretaryWorkflowBadgeTests
{
    [Theory]
    [InlineData(SecretaryDashboardUiStatus.SupervisorNotSelected, "text-bg-secondary")]
    [InlineData(SecretaryDashboardUiStatus.SupervisorPendingConfirmation, "text-bg-warning")]
    [InlineData(SecretaryDashboardUiStatus.SupervisorRejected, "text-bg-danger")]
    [InlineData(SecretaryDashboardUiStatus.AwaitingTopicSubmission, "text-bg-info")]
    [InlineData(SecretaryDashboardUiStatus.TopicPendingSupervisor, "text-bg-warning")]
    [InlineData(SecretaryDashboardUiStatus.TopicPendingHead, "text-bg-warning")]
    [InlineData(SecretaryDashboardUiStatus.TopicRejected, "text-bg-danger")]
    [InlineData(SecretaryDashboardUiStatus.AwaitingReviewerAssignment, "text-bg-primary")]
    [InlineData(SecretaryDashboardUiStatus.WorkInProgress, "text-bg-primary")]
    public void ResolveBadgeClass_KnownStatus_TakesPrecedenceOverAdmissionAndLifecycle(string status, string expected)
    {
        Assert.Equal(expected, SecretaryWorkflowStatusDisplay.ResolveBadgeClass(
            status, DiplomaLifecycleStatus.Admitted, AdmissionStep.ExternalReview));
    }

    [Fact]
    public void ResolveBadgeClass_UnknownStatus_UsesAdmissionThenLifecycleThenDefault()
    {
        Assert.Equal(UkrainianDisplay.AdmissionStepBadgeClass(AdmissionStep.ExternalReview),
            SecretaryWorkflowStatusDisplay.ResolveBadgeClass("unknown", DiplomaLifecycleStatus.Admitted, AdmissionStep.ExternalReview));
        Assert.Equal("bg-success", SecretaryWorkflowStatusDisplay.ResolveBadgeClass(null, DiplomaLifecycleStatus.Admitted, null));
        Assert.Equal("text-bg-secondary", SecretaryWorkflowStatusDisplay.ResolveBadgeClass("unknown", null, null));
    }
}
