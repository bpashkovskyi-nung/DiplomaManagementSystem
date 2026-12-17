using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Secretary;

internal sealed class SecretaryDiplomaListService(
    IDefenceSessionQueries defenceSessionQueries,
    IStudyGroupQueries studyGroupQueries,
    IDiplomaQueries diplomaQueries,
    ITopicVersionQueries topicVersionQueries,
    IUserDisplayQueries userDisplayQueries) : ISecretaryDiplomaListService
{
    public async Task<DiplomaListPageDto?> GetListAsync(
        Guid sessionId,
        DiplomaListFilterDto filter,
        CancellationToken cancellationToken = default)
    {
        DefenceSessionType? sessionType = await defenceSessionQueries.GetTypeAsync(sessionId, cancellationToken);
        if (sessionType is null)
        {
            return null;
        }

        List<StudyGroupOption> studyGroupOptions = await studyGroupQueries.ListOptionsForSessionAsync(
            sessionId,
            cancellationToken);
        var studyGroups = studyGroupOptions
            .Select(option => new StudyGroupFilterOptionDto(option.Id, option.Name))
            .ToList();

        List<Diploma> diplomas = await diplomaQueries.ListForSessionReadAsync(sessionId, cancellationToken);
        if (diplomas.Count == 0)
        {
            return new DiplomaListPageDto(sessionId, sessionType.Value, [], filter, studyGroups);
        }

        var userIds = diplomas
            .Select(diploma => diploma.StudentId)
            .Concat(diplomas.Where(diploma => diploma.SupervisorId.HasValue).Select(diploma => diploma.SupervisorId!.Value))
            .Concat(diplomas.Where(diploma => diploma.ReviewerId.HasValue).Select(diploma => diploma.ReviewerId!.Value))
            .ToHashSet();

        Dictionary<Guid, ApplicationUser> users = await userDisplayQueries.LoadUsersAsync(userIds, cancellationToken);

        var studyGroupIds = users.Values
            .Where(user => user.StudyGroupId.HasValue)
            .Select(user => user.StudyGroupId!.Value)
            .ToHashSet();

        Dictionary<Guid, string> studyGroupNames = await userDisplayQueries.LoadStudyGroupNamesAsync(
            studyGroupIds,
            cancellationToken);

        Dictionary<Guid, TopicVersionStatus>? latestTopicStatuses = null;
        if (filter.TopicVersionStatus.HasValue)
        {
            latestTopicStatuses = await topicVersionQueries.GetLatestStatusesAsync(
                diplomas.Select(diploma => diploma.Id).ToHashSet(),
                cancellationToken);
        }

        IEnumerable<Diploma> filtered = DiplomaListFilterApplicator.Apply(
            diplomas,
            filter,
            users,
            latestTopicStatuses);

        List<DiplomaListItemDto> items = SecretaryDiplomaListProjection.MapListItems(
            filtered,
            users,
            studyGroupNames,
            preserveOrder: true);

        return new DiplomaListPageDto(sessionId, sessionType.Value, items, filter, studyGroups)
        {
            Supervisors = SecretaryDiplomaListProjection.People(diplomas.Select(d => d.SupervisorId), users),
            Reviewers = SecretaryDiplomaListProjection.People(diplomas.Select(d => d.ReviewerId), users),
        };
    }
}
