using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Mapping;

namespace DiplomaManagementSystem.Web.Tests.Mapping;

public sealed class SecretaryDashboardStatusMappingTests
{
    [Theory]
    [InlineData(SecretaryDashboardUiStatus.SupervisorRejected, "Керівник відхилив заявку", "text-bg-danger")]
    [InlineData(SecretaryDashboardUiStatus.TopicRejected, "Тема відхилена — очікує нову подачу", "text-bg-danger")]
    [InlineData(SecretaryDashboardUiStatus.AwaitingReviewerAssignment, "Очікує призначення рецензента", "text-bg-primary")]
    [InlineData(SecretaryDashboardUiStatus.TopicPendingHead, "Тема на затвердженні в завідувача", "text-bg-warning")]
    public void Map_StatusBucket_UsesMeaningfulLabelAndBadge(string status, string label, string badge)
    {
        SecretaryDashboardBucketDto bucket = new(DiplomaLifecycleStatus.DocumentsInProgress, null, 3, status);
        var model = SecretaryDashboardViewModelMapper.Map(new SecretaryDashboardDto(
            Guid.NewGuid(), DefenceSessionType.Bachelor, "Сесія", [bucket], 3));
        var mapped = Assert.Single(model.Buckets);
        Assert.Equal(label, mapped.Label);
        Assert.Equal(badge, mapped.BadgeClass);
        Assert.Equal(3, mapped.Count);
    }

    [Fact]
    public void Map_AwaitingCorrection_OverridesBadgeForKnownStatus()
    {
        SecretaryDashboardBucketDto bucket = new(DiplomaLifecycleStatus.DocumentsInProgress,
            AdmissionStep.ExternalReview, 1, SecretaryDashboardUiStatus.TopicRejected, AwaitingAdmissionCorrection: true);
        var model = SecretaryDashboardViewModelMapper.Map(new SecretaryDashboardDto(
            Guid.NewGuid(), DefenceSessionType.Master, "Сесія", [bucket], 1));
        var mapped = Assert.Single(model.Buckets);
        Assert.Equal("text-bg-warning", mapped.BadgeClass);
        Assert.Equal("Тема відхилена — очікує нову подачу", mapped.Label);
    }
}
