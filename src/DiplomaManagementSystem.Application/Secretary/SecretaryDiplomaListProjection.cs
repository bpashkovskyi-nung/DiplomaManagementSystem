using DiplomaManagementSystem.Application.Common;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Secretary;

internal static class SecretaryDiplomaListProjection
{
    private const string MissingLabel = "—";
    private static readonly int OutcomeStepTotal = AdmissionStepSequence.OutcomeSteps.Count;

    public static DiplomaListItemDto MapListItem(
        Diploma diploma,
        IReadOnlyDictionary<Guid, ApplicationUser> users,
        IReadOnlyDictionary<Guid, string> studyGroupNames)
    {
        users.TryGetValue(diploma.StudentId, out ApplicationUser? student);

        string? supervisorName = null;
        if (diploma.SupervisorAssignmentStatus != SupervisorAssignmentStatus.Rejected
            && diploma.SupervisorId.HasValue
            && users.TryGetValue(diploma.SupervisorId.Value, out ApplicationUser? supervisor))
        {
            supervisorName = supervisor.FullName;
        }

        string studyGroupName = MissingLabel;
        if (student?.StudyGroupId is Guid groupId
            && studyGroupNames.TryGetValue(groupId, out string? name))
        {
            studyGroupName = name;
        }

        int completed = AdmissionStepSequence.OutcomeSteps
            .Count(step => AdmissionStepStatusResolver.HasPassingAttempt(
                step,
                diploma.AdmissionStepAttempts));

        string? topicTitle = diploma.TopicVersions
            .OrderByDescending(version => version.VersionNumber)
            .Select(version => version.Title)
            .FirstOrDefault();
        DetailedStatus? detailedStatus = ResolveDetailedStatus(diploma);

        return new DiplomaListItemDto(
            diploma.Id,
            student?.FullName ?? MissingLabel,
            student?.Email ?? string.Empty,
            studyGroupName,
            supervisorName,
            topicTitle,
            diploma.LifecycleStatus,
            diploma.AdmissionStatus,
            diploma.CurrentAdmissionStep,
            completed,
            OutcomeStepTotal,
            detailedStatus?.Display,
            detailedStatus?.Key,
            diploma.AwaitingAdmissionCorrection,
            diploma.ReviewerId is Guid reviewerId && users.TryGetValue(reviewerId, out ApplicationUser? reviewer)
                ? reviewer.FullName : null,
            diploma.SupervisorId, diploma.ReviewerId);
    }

    public static List<DiplomaListItemDto> MapListItems(
        IEnumerable<Diploma> diplomas,
        IReadOnlyDictionary<Guid, ApplicationUser> users,
        IReadOnlyDictionary<Guid, string> studyGroupNames,
        bool preserveOrder = false)
    {
        IEnumerable<DiplomaListItemDto> items = diplomas.Select(diploma => MapListItem(diploma, users, studyGroupNames));
        if (!preserveOrder)
        {
            items = items.OrderBy(item => PersonNameSort.SurnameKey(item.StudentFullName), StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(item => item.StudentFullName, StringComparer.CurrentCultureIgnoreCase);
        }

        return items.ToList();
    }

    public static IReadOnlyList<DiplomaPersonOptionDto> People(
        IEnumerable<Guid?> ids, IReadOnlyDictionary<Guid, ApplicationUser> users) =>
        ids.Where(id => id.HasValue && users.ContainsKey(id.Value))
            .Select(id => new DiplomaPersonOptionDto(id!.Value, users[id.Value].FullName))
            .DistinctBy(person => person.Id)
            .OrderBy(person => person.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    private static DetailedStatus? ResolveDetailedStatus(Diploma diploma)
    {
        if (diploma.LifecycleStatus == DiplomaLifecycleStatus.AwaitingSupervisor)
        {
            if (diploma.SupervisorAssignmentStatus == SupervisorAssignmentStatus.Pending
                && diploma.SupervisorId is null)
            {
                return new(
                    SecretaryDashboardUiStatus.SupervisorNotSelected,
                    "Керівника не обрано");
            }

            if (SupervisorAssignmentRules.HasPendingRequest(
                    diploma.SupervisorAssignmentStatus,
                    diploma.SupervisorId))
            {
                return new(
                    SecretaryDashboardUiStatus.SupervisorPendingConfirmation,
                    "Керівника обрано — очікує підтвердження");
            }

            if (diploma.SupervisorAssignmentStatus == SupervisorAssignmentStatus.Rejected)
            {
                return new(
                    SecretaryDashboardUiStatus.SupervisorRejected,
                    "Керівник відхилив заявку");
            }
        }

        if (diploma.LifecycleStatus == DiplomaLifecycleStatus.SupervisorConfirmed)
        {
            return new(
                SecretaryDashboardUiStatus.AwaitingTopicSubmission,
                "Очікує подання теми");
        }

        DiplomaTopicVersion? latestTopic = diploma.TopicVersions
            .OrderByDescending(version => version.VersionNumber)
            .FirstOrDefault();

        if (diploma.LifecycleStatus == DiplomaLifecycleStatus.TopicInReview)
        {
            return latestTopic?.Status switch
            {
                TopicVersionStatus.PendingSupervisor => new(
                    SecretaryDashboardUiStatus.TopicPendingSupervisor,
                    "Тема на розгляді в керівника"),
                TopicVersionStatus.PendingHead => new(
                    SecretaryDashboardUiStatus.TopicPendingHead,
                    "Тема на затвердженні в завідувача"),
                TopicVersionStatus.Rejected => new(
                    SecretaryDashboardUiStatus.TopicRejected,
                    "Тема відхилена — очікує нову подачу"),
                _ => null,
            };
        }

        if (diploma.LifecycleStatus == DiplomaLifecycleStatus.TopicApproved)
        {
            return new(
                SecretaryDashboardUiStatus.AwaitingReviewerAssignment,
                "Очікує призначення рецензента");
        }

        if (diploma.LifecycleStatus == DiplomaLifecycleStatus.WorkInProgressByStudent)
        {
            return diploma.ReviewAssignmentStatus == ReviewAssignmentStatus.NotAssigned
                ? new(
                    SecretaryDashboardUiStatus.AwaitingReviewerAssignment,
                    "Очікує призначення рецензента")
                : new(
                    SecretaryDashboardUiStatus.WorkInProgress,
                    "Робота в процесі");
        }

        if (diploma.LifecycleStatus == DiplomaLifecycleStatus.DocumentsInProgress
            && diploma.CurrentAdmissionStep is AdmissionStep step)
        {
            return new(
                null,
                WorkflowUkrainianLabels.FormatAdmissionWaitLabel(step, diploma.AwaitingAdmissionCorrection));
        }

        return null;
    }

    private sealed record DetailedStatus(string? Key, string Display);
}
