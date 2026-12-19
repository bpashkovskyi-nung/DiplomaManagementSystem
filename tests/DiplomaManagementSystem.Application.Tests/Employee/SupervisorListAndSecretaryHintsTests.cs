using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class SupervisorListAndSecretaryHintsTests
{
    [Theory]
    [InlineData(SupervisorAssignmentStatus.Pending, true, true, "підтвердження")]
    [InlineData(SupervisorAssignmentStatus.Rejected, true, true, "іншого керівника")]
    [InlineData(SupervisorAssignmentStatus.Pending, false, false, "заархівована")]
    public void Build_SecretaryWaitingSupervisor_ExplainsNextAction(
        SupervisorAssignmentStatus status, bool assigned, bool active, string expected)
    {
        Diploma diploma = new() { SupervisorAssignmentStatus = status, SupervisorId = assigned ? Guid.NewGuid() : null };
        var progress = StudentWorkflowProgressBuilder.Build(diploma, active, WorkflowAudience.Secretary);
        Assert.Equal(StudentWorkflowStepState.Current, progress.Steps[0].State);
        Assert.Contains(expected, progress.CurrentStepHint, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(TopicVersionStatus.PendingSupervisor, "керівник")]
    [InlineData(TopicVersionStatus.PendingHead, "завідувач")]
    [InlineData(TopicVersionStatus.Rejected, "нову версію")]
    public void Build_SecretaryTopicReview_ExplainsResponsibleRole(TopicVersionStatus status, string expected)
    {
        Diploma diploma = new()
        {
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            TopicVersions = [new DiplomaTopicVersion { VersionNumber = 2, Status = status }]
        };
        var progress = StudentWorkflowProgressBuilder.Build(diploma, true, WorkflowAudience.Secretary);
        Assert.Equal(StudentWorkflowStepState.Current, progress.Steps[1].State);
        Assert.Contains(expected, progress.CurrentStepHint, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetListAsync_FilteredRows_KeepsUnfilteredReviewerOptions()
    {
        Guid supervisor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Diploma first = new() { Id = Guid.NewGuid(), StudentId = student, SupervisorId = supervisor, ReviewerId = reviewer };
        Diploma second = new() { Id = Guid.NewGuid(), StudentId = other, SupervisorId = supervisor };
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.ListForSupervisorReadAsync), method.Name);
            Assert.Equal(supervisor, args[0]);
            return Task.FromResult(new List<Diploma> { first, second });
        });
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, _) => method.Name switch
        {
            nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(new Dictionary<Guid, ApplicationUser>
            {
                [student] = new() { FullName = "Student One", StudyGroupId = group },
                [other] = new() { FullName = "Student Two" },
                [supervisor] = new() { FullName = "Supervisor" },
                [reviewer] = new() { FullName = "Reviewer" }
            }),
            nameof(IUserDisplayQueries.LoadStudyGroupNamesAsync) => Task.FromResult(new Dictionary<Guid, string> { [group] = "Group" }),
            _ => throw new InvalidOperationException(method.Name)
        });
        SupervisorDiplomaListService service = new(queries, users);
        DiplomaListFilterDto filter = new(null, null, null, null, null, null, ReviewerId: reviewer);

        var result = await service.GetListAsync(supervisor, filter);

        Assert.Equal(first.Id, Assert.Single(result.Items).Id);
        Assert.Equal(supervisor, Assert.Single(result.Supervisors).Id);
        Assert.Equal(reviewer, Assert.Single(result.Reviewers).Id);
        Assert.Equal(group, Assert.Single(result.StudyGroups).Id);
    }
}
