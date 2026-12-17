using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Entities;

namespace DiplomaManagementSystem.Application.Employee;

internal sealed class ReviewerDiplomaListService(
    IDiplomaQueries diplomaQueries,
    IUserDisplayQueries userDisplayQueries) : IReviewerDiplomaListService
{
    public async Task<ReviewerDiplomaListPageDto> GetListAsync(
        Guid reviewerId,
        DiplomaListFilterDto filter,
        CancellationToken cancellationToken = default)
    {
        List<Diploma> diplomas = await diplomaQueries.ListForReviewerReadAsync(reviewerId, cancellationToken);
        if (diplomas.Count == 0)
        {
            return new ReviewerDiplomaListPageDto([], filter, []);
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

        var studyGroups = studyGroupNames
            .OrderBy(pair => pair.Value, StringComparer.CurrentCultureIgnoreCase)
            .Select(pair => new StudyGroupFilterOptionDto(pair.Key, pair.Value))
            .ToList();

        IEnumerable<Diploma> filtered = DiplomaListFilterApplicator.Apply(diplomas, filter, users);

        List<DiplomaListItemDto> items = SecretaryDiplomaListProjection.MapListItems(
            filtered,
            users,
            studyGroupNames,
            preserveOrder: true);

        return new ReviewerDiplomaListPageDto(items, filter, studyGroups)
        {
            Supervisors = SecretaryDiplomaListProjection.People(diplomas.Select(d => d.SupervisorId), users),
            Reviewers = SecretaryDiplomaListProjection.People(diplomas.Select(d => d.ReviewerId), users),
        };
    }
}
