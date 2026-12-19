using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class SupervisorQueueProjectionTests
{
    [Fact]
    public async Task GetPendingStudentsAsync_SharedGroup_LoadsCapacityOnceAndPreservesMissingDisplay()
    {
        Guid supervisor = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Diploma first = new() { Id = Guid.NewGuid(), StudentId = Guid.NewGuid() };
        Diploma second = new() { Id = Guid.NewGuid(), StudentId = Guid.NewGuid() };
        Diploma missing = new() { Id = Guid.NewGuid(), StudentId = Guid.NewGuid() };
        IDiplomaQueries diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, args) =>
        {
            Assert.Equal(supervisor, args[0]);
            return Task.FromResult(new List<Diploma> { first, second, missing });
        });
        IUserDisplayQueries displays = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, _) =>
            Task.FromResult(new Dictionary<Guid, StudentDisplayInfo>
            {
                [first.StudentId] = new("Бондар Анна", "Група", group),
                [second.StudentId] = new("Коваль Іван", "Група", group),
            }));
        int calls = 0;
        IEmployeeWorkloadLimitService workload = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((_, args) =>
        {
            Assert.Equal(group, args[0]);
            Assert.Equal(supervisor, args[1]);
            calls++;
            return Task.FromResult((2, (int?)3));
        });
        SupervisorWorkflowService service = new(null!, diplomas, null!, null!, displays, null!, null!, workload,
            null!, null!, null!, null!, null!, null!);

        var result = await service.GetPendingStudentsAsync(supervisor);

        Assert.Equal(1, calls);
        Assert.Equal(3, result.Count);
        Assert.Equal(2, result.Single(x => x.DiplomaId == first.Id).ConfirmedInGroup);
        Assert.Equal(3, result.Single(x => x.DiplomaId == second.Id).MaxStudentsInGroup);
        Assert.Null(result.Single(x => x.DiplomaId == missing.Id).MaxStudentsInGroup);
    }

    [Fact]
    public async Task GetTopicReviewsAsync_NoVersions_SkipsDisplayLookup()
    {
        IDiplomaQueries unused = null!;
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) =>
            Task.FromResult(new List<DiplomaTopicVersion>()));
        SupervisorWorkflowService service = new(null!, unused, topics, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!);

        Assert.Empty(await service.GetTopicReviewsAsync(Guid.NewGuid()));
    }
}
