using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Web;

internal static class SecretaryWorkflowStatusDisplay
{
    public static string ResolveBadgeClass(
        string? statusKey,
        DiplomaLifecycleStatus? lifecycleStatus,
        AdmissionStep? admissionStep)
    {
        string? badgeClass = statusKey switch
        {
            SecretaryDashboardUiStatus.SupervisorNotSelected => "text-bg-secondary",
            SecretaryDashboardUiStatus.SupervisorPendingConfirmation => "text-bg-warning",
            SecretaryDashboardUiStatus.SupervisorRejected => "text-bg-danger",
            SecretaryDashboardUiStatus.AwaitingTopicSubmission => "text-bg-info",
            SecretaryDashboardUiStatus.TopicPendingSupervisor => "text-bg-warning",
            SecretaryDashboardUiStatus.TopicPendingHead => "text-bg-warning",
            SecretaryDashboardUiStatus.TopicRejected => "text-bg-danger",
            SecretaryDashboardUiStatus.AwaitingReviewerAssignment => "text-bg-primary",
            SecretaryDashboardUiStatus.WorkInProgress => "text-bg-primary",
            _ => null,
        };

        if (badgeClass is not null)
        {
            return badgeClass;
        }

        if (admissionStep is { } step)
        {
            return UkrainianDisplay.AdmissionStepBadgeClass(step);
        }

        return lifecycleStatus is { } status
            ? UkrainianDisplay.LifecycleBadgeClass(status)
            : "text-bg-secondary";
    }
}
