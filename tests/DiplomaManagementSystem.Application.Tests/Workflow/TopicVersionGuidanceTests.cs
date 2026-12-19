using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class TopicVersionGuidanceTests
{
    [Fact]
    public void BuildSubmitTopicBlockedReason_OlderPendingAndLatestRejected_RequestsResubmission()
    {
        DiplomaTopicVersion[] versions =
        [
            new() { VersionNumber = 3, Status = TopicVersionStatus.Rejected },
            new() { VersionNumber = 1, Status = TopicVersionStatus.PendingSupervisor },
        ];

        string? reason = DiplomaWorkflowGuidance.BuildSubmitTopicBlockedReason(
            true, true, SupervisorAssignmentStatus.Confirmed, versions);

        Assert.Equal(WorkflowGuidanceMessages.TopicRejectedResubmit, reason);
    }

    [Fact]
    public void BuildSubmitTopicBlockedReason_ApprovedEarlierVersion_PreventsResubmission()
    {
        DiplomaTopicVersion[] versions =
        [
            new() { VersionNumber = 1, Status = TopicVersionStatus.Approved },
            new() { VersionNumber = 2, Status = TopicVersionStatus.Rejected },
        ];

        string? reason = DiplomaWorkflowGuidance.BuildSubmitTopicBlockedReason(
            true, true, SupervisorAssignmentStatus.Confirmed, versions);

        Assert.Equal(WorkflowGuidanceMessages.TopicAlreadyApproved, reason);
    }

    [Fact]
    public void BuildSubmitTopicBlockedReason_ArchivedSession_TakesPriorityOverPendingTopic()
    {
        DiplomaTopicVersion[] versions = [new() { VersionNumber = 1, Status = TopicVersionStatus.PendingHead }];

        string? reason = DiplomaWorkflowGuidance.BuildSubmitTopicBlockedReason(
            true, false, SupervisorAssignmentStatus.Confirmed, versions);

        Assert.Equal(WorkflowGuidanceMessages.SessionArchivedTopic, reason);
    }
}
