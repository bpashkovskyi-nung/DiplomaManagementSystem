using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Secretary;

internal sealed class SecretaryDashboardService(
    IDefenceSessionQueries defenceSessionQueries,
    IDiplomaQueries diplomaQueries) : ISecretaryDashboardService
{
    public async Task<SecretaryDashboardDto?> GetDashboardAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        DefenceSessionSummary? session = await defenceSessionQueries.FindSummaryAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return null;
        }

        List<DiplomaDashboardState> diplomas = await diplomaQueries.ListDashboardStatesForSessionAsync(
            sessionId,
            cancellationToken);

        List<SecretaryDashboardBucketDto> buckets = [];

        AddSupervisorQueues(buckets, diplomas);
        AddTopicQueues(buckets, diplomas);
        AddWorkQueues(buckets, diplomas);
        AddAdmissionStepQueues(buckets, diplomas);
        AddLifecycleBucket(buckets, diplomas, DiplomaLifecycleStatus.ReadyForAdmission);
        AddLifecycleBucket(buckets, diplomas, DiplomaLifecycleStatus.Admitted);

        return new SecretaryDashboardDto(
            session.Id,
            session.Type,
            SecretarySessionLabel.Format(session.Year, session.Type, session.Semester),
            buckets,
            diplomas.Count);
    }

    private static void AddSupervisorQueues(
        List<SecretaryDashboardBucketDto> buckets,
        IReadOnlyList<DiplomaDashboardState> diplomas)
    {
        List<DiplomaDashboardState> awaitingSupervisor = diplomas
            .Where(diploma => diploma.LifecycleStatus == DiplomaLifecycleStatus.AwaitingSupervisor)
            .ToList();

        buckets.Add(new(
            DiplomaLifecycleStatus.AwaitingSupervisor,
            null,
            awaitingSupervisor.Count(diploma =>
                diploma.SupervisorAssignmentStatus == SupervisorAssignmentStatus.Pending
                && diploma.SupervisorId is null),
            SecretaryDashboardUiStatus.SupervisorNotSelected,
            SupervisorAssignmentStatus.Pending,
            false));

        buckets.Add(new(
            DiplomaLifecycleStatus.AwaitingSupervisor,
            null,
            awaitingSupervisor.Count(diploma =>
                SupervisorAssignmentRules.HasPendingRequest(
                    diploma.SupervisorAssignmentStatus,
                    diploma.SupervisorId)),
            SecretaryDashboardUiStatus.SupervisorPendingConfirmation,
            SupervisorAssignmentStatus.Pending,
            true));

        buckets.Add(new(
            DiplomaLifecycleStatus.AwaitingSupervisor,
            null,
            awaitingSupervisor.Count(diploma =>
                diploma.SupervisorAssignmentStatus == SupervisorAssignmentStatus.Rejected),
            SecretaryDashboardUiStatus.SupervisorRejected,
            SupervisorAssignmentStatus.Rejected));
    }

    private static void AddTopicQueues(
        List<SecretaryDashboardBucketDto> buckets,
        IReadOnlyList<DiplomaDashboardState> diplomas)
    {
        buckets.Add(new(
            DiplomaLifecycleStatus.SupervisorConfirmed,
            null,
            diplomas.Count(diploma => diploma.LifecycleStatus == DiplomaLifecycleStatus.SupervisorConfirmed),
            SecretaryDashboardUiStatus.AwaitingTopicSubmission));

        List<DiplomaDashboardState> topicInReview = diplomas
            .Where(diploma => diploma.LifecycleStatus == DiplomaLifecycleStatus.TopicInReview)
            .ToList();

        buckets.Add(new(
            DiplomaLifecycleStatus.TopicInReview,
            null,
            topicInReview.Count(diploma => diploma.LatestTopicStatus == TopicVersionStatus.PendingSupervisor),
            SecretaryDashboardUiStatus.TopicPendingSupervisor,
            TopicVersionStatus: TopicVersionStatus.PendingSupervisor));

        buckets.Add(new(
            DiplomaLifecycleStatus.TopicInReview,
            null,
            topicInReview.Count(diploma => diploma.LatestTopicStatus == TopicVersionStatus.PendingHead),
            SecretaryDashboardUiStatus.TopicPendingHead,
            TopicVersionStatus: TopicVersionStatus.PendingHead));

        buckets.Add(new(
            DiplomaLifecycleStatus.TopicInReview,
            null,
            topicInReview.Count(diploma => diploma.LatestTopicStatus == TopicVersionStatus.Rejected),
            SecretaryDashboardUiStatus.TopicRejected,
            TopicVersionStatus: TopicVersionStatus.Rejected));

    }

    private static void AddWorkQueues(
        List<SecretaryDashboardBucketDto> buckets,
        IReadOnlyList<DiplomaDashboardState> diplomas)
    {
        buckets.Add(new(
            DiplomaLifecycleStatus.TopicApproved,
            null,
            diplomas.Count(diploma => diploma.LifecycleStatus == DiplomaLifecycleStatus.TopicApproved),
            SecretaryDashboardUiStatus.AwaitingReviewerAssignment));

        buckets.Add(new(
            DiplomaLifecycleStatus.WorkInProgressByStudent,
            null,
            diplomas.Count(diploma =>
                diploma.LifecycleStatus == DiplomaLifecycleStatus.WorkInProgressByStudent
                && diploma.ReviewAssignmentStatus != ReviewAssignmentStatus.NotAssigned),
            SecretaryDashboardUiStatus.WorkInProgress,
            HasReviewerAssigned: true));
    }

    private static void AddAdmissionStepQueues(
        List<SecretaryDashboardBucketDto> buckets,
        IReadOnlyList<DiplomaDashboardState> diplomas)
    {
        foreach (AdmissionStep step in Enum.GetValues<AdmissionStep>().OrderBy(step => step))
        {
            List<DiplomaDashboardState> onStep = diplomas
                .Where(diploma =>
                    diploma.LifecycleStatus == DiplomaLifecycleStatus.DocumentsInProgress
                    && diploma.CurrentAdmissionStep == step)
                .ToList();

            buckets.Add(new SecretaryDashboardBucketDto(
                null,
                step,
                onStep.Count(diploma => !diploma.AwaitingAdmissionCorrection),
                AwaitingAdmissionCorrection: false));

            if (!AdmissionStepSequence.AcceptsOutcome(step))
            {
                continue;
            }

            buckets.Add(new SecretaryDashboardBucketDto(
                null,
                step,
                onStep.Count(diploma => diploma.AwaitingAdmissionCorrection),
                AwaitingAdmissionCorrection: true));
        }
    }

    private static void AddLifecycleBucket(
        List<SecretaryDashboardBucketDto> buckets,
        IReadOnlyList<DiplomaDashboardState> diplomas,
        DiplomaLifecycleStatus status)
    {
        int count = diplomas.Count(diploma => diploma.LifecycleStatus == status);
        buckets.Add(new SecretaryDashboardBucketDto(status, null, count));
    }
}
