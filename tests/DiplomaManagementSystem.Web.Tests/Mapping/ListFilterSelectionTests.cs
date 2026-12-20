using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Mapping;

namespace DiplomaManagementSystem.Web.Tests.Mapping;

public sealed class ListFilterSelectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MapStudents_PeopleAndGroups_PreservesSelectionAndDeduplicates(bool reviewer)
    {
        Guid supervisor = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        DiplomaListFilterDto filter = new(DiplomaLifecycleStatus.AwaitingFormattingReview, null, null, group, "test")
        {
            SupervisorId = supervisor,
            ReviewerId = other,
            Sort = "name",
            Descending = true,
        };
        DiplomaPersonOptionDto[] people = [new(supervisor, "Supervisor"), new(supervisor, "Supervisor"), new(other, "Reviewer")];
        StudyGroupFilterOptionDto[] groups = [new(group, "Group")];
        var model = reviewer
            ? SecretaryListViewModelMapper.MapReviewerStudents(
                new ReviewerDiplomaListPageDto([], filter, groups) { Supervisors = people, Reviewers = people }, filter, false, true)
            : SecretaryListViewModelMapper.MapSupervisorStudents(
                new SupervisorDiplomaListPageDto([], filter, groups) { Supervisors = people, Reviewers = people }, filter, true, false);

        Assert.Equal(!reviewer, model.ShowSupervisorColumn);
        Assert.Equal(reviewer, model.ShowDetailsLink);
        Assert.Equal(3, model.Filter.Supervisors.Count);
        Assert.Equal(supervisor.ToString(), Assert.Single(model.Filter.Supervisors.Where(p => p.Selected)).Value);
        Assert.Equal(other.ToString(), Assert.Single(model.Filter.Reviewers.Where(p => p.Selected)).Value);
        Assert.Equal(group.ToString(), Assert.Single(model.Filter.StudyGroups.Where(p => p.Selected)).Value);
        Assert.True(model.Filter.Descending);
    }
}
