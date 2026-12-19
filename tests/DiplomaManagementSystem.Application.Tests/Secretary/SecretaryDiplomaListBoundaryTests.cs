using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryDiplomaListBoundaryTests
{
    [Fact]
    public async Task GetListAsync_UnknownSession_ReturnsNullWithoutLoadingDiplomas()
    {
        var sessions = WorkflowBoundaryTests.Stub.Make<IDefenceSessionQueries>((method, _) =>
        {
            Assert.Equal(nameof(IDefenceSessionQueries.GetTypeAsync), method.Name);
            return Task.FromResult<DefenceSessionType?>(null);
        });
        SecretaryDiplomaListService service = new(sessions, null!, null!, null!, null!);

        Assert.Null(await service.GetListAsync(Guid.NewGuid(), new DiplomaListFilterDto(null, null, null, null, null, null)));
    }

    [Fact]
    public async Task GetListAsync_CombinedFilters_PreservesOptionsFromUnfilteredPopulation()
    {
        Guid session = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid otherSupervisor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        Guid otherStudent = Guid.NewGuid();
        Diploma matching = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            SupervisorId = supervisor,
            ReviewerId = reviewer,
            LifecycleStatus = DiplomaLifecycleStatus.DocumentsInProgress,
            CurrentAdmissionStep = AdmissionStep.ExternalReview,
            ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned
        };
        Diploma other = new()
        {
            Id = Guid.NewGuid(),
            StudentId = otherStudent,
            SupervisorId = otherSupervisor,
            LifecycleStatus = DiplomaLifecycleStatus.WorkInProgressByStudent
        };
        var sessions = WorkflowBoundaryTests.Stub.Make<IDefenceSessionQueries>((_, _) => Task.FromResult<DefenceSessionType?>(DefenceSessionType.Master));
        var groups = WorkflowBoundaryTests.Stub.Make<IStudyGroupQueries>((_, _) =>
            Task.FromResult(new List<StudyGroupOption> { new(group, "Group") }));
        var diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult(new List<Diploma> { matching, other }));
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, _) => method.Name switch
        {
            nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(new Dictionary<Guid, ApplicationUser>
            {
                [student] = new() { Id = student, FullName = "Student One", Email = "one@example.invalid", StudyGroupId = group },
                [otherStudent] = new() { Id = otherStudent, FullName = "Student Two" },
                [supervisor] = new() { Id = supervisor, FullName = "Supervisor One" },
                [otherSupervisor] = new() { Id = otherSupervisor, FullName = "Supervisor Two" },
                [reviewer] = new() { Id = reviewer, FullName = "Reviewer One" }
            }),
            nameof(IUserDisplayQueries.LoadStudyGroupNamesAsync) => Task.FromResult(new Dictionary<Guid, string> { [group] = "Group" }),
            _ => throw new InvalidOperationException(method.Name)
        });
        var topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((method, _) =>
        {
            Assert.Equal(nameof(ITopicVersionQueries.GetLatestStatusesAsync), method.Name);
            return Task.FromResult(new Dictionary<Guid, TopicVersionStatus> { [matching.Id] = TopicVersionStatus.Approved });
        });
        SecretaryDiplomaListService service = new(sessions, groups, diplomas, topics, users);
        DiplomaListFilterDto filter = new(DiplomaLifecycleStatus.DocumentsInProgress, AdmissionStep.ExternalReview,
            null, null, group, " ONE ", TopicVersionStatus: TopicVersionStatus.Approved,
            SupervisorId: supervisor, ReviewerId: reviewer);

        DiplomaListPageDto page = Assert.IsType<DiplomaListPageDto>(await service.GetListAsync(session, filter));

        DiplomaListItemDto item = Assert.Single(page.Items);
        Assert.Equal(matching.Id, item.Id);
        Assert.Equal("Group", item.StudyGroupName);
        Assert.Equal("Reviewer One", item.ReviewerName);
        Assert.Equal(2, page.Supervisors.Count);
        Assert.Equal(reviewer, Assert.Single(page.Reviewers).Id);
        Assert.Equal(group, Assert.Single(page.StudyGroups).Id);
    }
}
