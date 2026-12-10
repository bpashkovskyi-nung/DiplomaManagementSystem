using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Secretary.Models;

namespace DiplomaManagementSystem.Web.Mapping;

internal static class SecretaryDashboardViewModelMapper
{
    public static SecretaryDashboardViewModel Map(SecretaryDashboardDto dashboard) => new()
    {
        SessionId = dashboard.SessionId,
        SessionType = dashboard.SessionType,
        SessionLabel = dashboard.SessionLabel,
        TotalDiplomas = dashboard.TotalDiplomas,
        Buckets = dashboard.Buckets.Select(MapBucket).ToList(),
    };

    private static SecretaryDashboardBucketViewModel MapBucket(SecretaryDashboardBucketDto item) => new()
    {
        LifecycleStatus = item.LifecycleStatus,
        AdmissionStep = item.AdmissionStep,
        SupervisorAssignmentStatus = item.SupervisorAssignmentStatus,
        HasSupervisorId = item.HasSupervisorId,
        TopicVersionStatus = item.TopicVersionStatus,
        ReviewAssignmentStatus = item.ReviewAssignmentStatus,
        HasReviewerAssigned = item.HasReviewerAssigned,
        AwaitingAdmissionCorrection = item.AwaitingAdmissionCorrection,
        Label = ResolveLabel(item),
        BadgeClass = ResolveBadgeClass(item),
        Count = item.Count,
    };

    private static string ResolveLabel(SecretaryDashboardBucketDto item) =>
        item.UiStatusKey switch
        {
            SecretaryDashboardUiStatus.SupervisorNotSelected => "Керівника не обрано",
            SecretaryDashboardUiStatus.SupervisorPendingConfirmation => "Керівника обрано — очікує підтвердження",
            SecretaryDashboardUiStatus.SupervisorRejected => "Керівник відхилив заявку",
            SecretaryDashboardUiStatus.AwaitingTopicSubmission => "Очікує подання теми",
            SecretaryDashboardUiStatus.TopicPendingSupervisor => "Тема на розгляді в керівника",
            SecretaryDashboardUiStatus.TopicPendingHead => "Тема на затвердженні в завідувача",
            SecretaryDashboardUiStatus.TopicRejected => "Тема відхилена — очікує нову подачу",
            SecretaryDashboardUiStatus.AwaitingReviewerAssignment => "Очікує призначення рецензента",
            SecretaryDashboardUiStatus.WorkInProgress => "Робота в процесі",
            _ => item.AdmissionStep is { } step
                ? UkrainianDisplay.FormatSecretaryWorkflowStatus(
                    DiplomaLifecycleStatus.DocumentsInProgress,
                    step,
                    item.AwaitingAdmissionCorrection == true)
                : UkrainianDisplay.FormatDiplomaLifecycleStatus(item.LifecycleStatus!.Value),
        };

    private static string ResolveBadgeClass(SecretaryDashboardBucketDto item) =>
        item.AwaitingAdmissionCorrection == true
            ? "text-bg-warning"
            : SecretaryWorkflowStatusDisplay.ResolveBadgeClass(
                item.UiStatusKey,
                item.LifecycleStatus,
                item.AdmissionStep);
}
