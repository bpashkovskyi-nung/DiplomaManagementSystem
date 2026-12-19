using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class SupervisorDetailsReadModelTests
{
    [Fact]
    public async Task GetDetailsAsync_VisibleDiploma_MapsReadOnlyHeaderAndPeople()
    {
        Guid supervisor = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            SupervisorId = supervisor,
            DefenceSession = new DefenceSession { DepartmentId = department, Status = DefenceSessionStatus.Active },
        };
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindForSupervisorReadAsync), method.Name);
            Assert.Equal(supervisor, args[0]);
            Assert.Equal(diploma.Id, args[1]);
            return Task.FromResult<Diploma?>(diploma);
        });
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) => method.Name switch
        {
            nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(new Dictionary<Guid, ApplicationUser>
            {
                [student] = new() { Id = student, FullName = "Student", StudyGroupId = group },
                [supervisor] = new() { Id = supervisor, FullName = "Supervisor" },
            }),
            nameof(IUserDisplayQueries.LoadFullNamesAsync) => Task.FromResult(new Dictionary<Guid, string>()),
            nameof(IUserDisplayQueries.LoadEmployeeOptionsForDepartmentAsync) when Equals(args[0], department) =>
                Task.FromResult(new List<UserOption>()),
            _ => throw new InvalidOperationException(method.Name),
        });
        var groups = WorkflowBoundaryTests.Stub.Make<IStudyGroupQueries>((_, args) =>
        {
            Assert.Equal(group, args[0]);
            return Task.FromResult<string?>("Group");
        });
        var comments = WorkflowBoundaryTests.Stub.Make<IDiplomaCommentQueries>((_, _) =>
            Task.FromResult(new List<DiplomaComment>()));
        var docs = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((_, _) =>
            Task.FromResult(new DiplomaDocumentsBundleDto([], null, null, null)));
        var limits = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((_, _) =>
            Task.FromResult<IReadOnlyList<ReviewerAssignmentOptionDto>>([]));
        SupervisorDiplomaDetailsService service = new(queries, new DiplomaDetailsAssembler(users, groups, comments, docs, limits));

        var result = await service.GetDetailsAsync(supervisor, diploma.Id);

        Assert.NotNull(result);
        Assert.Equal(diploma.Id, result.Header.Id);
        Assert.False(result.Actions.CanAdmit);
    }
}
