using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class DiplomaDetailsContextCoverageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoadContextAsync_MissingStudent_UsesFallbackAndPreservesSessionState(bool active)
    {
        Guid department = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisor,
            ReviewerId = reviewer,
            DefenceSession = new DefenceSession
            {
                Id = Guid.NewGuid(),
                DepartmentId = department,
                Status = active ? DefenceSessionStatus.Active : DefenceSessionStatus.Archived,
            },
        };
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) =>
            method.Name switch
            {
                nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(new Dictionary<Guid, ApplicationUser>
                {
                    [supervisor] = new() { Id = supervisor, FullName = "Supervisor" },
                    [reviewer] = new() { Id = reviewer, FullName = "Reviewer" },
                }),
                nameof(IUserDisplayQueries.LoadFullNamesAsync) => Task.FromResult(new Dictionary<Guid, string>()),
                nameof(IUserDisplayQueries.LoadEmployeeOptionsForDepartmentAsync) when Equals(args[0], department) =>
                    Task.FromResult(new List<DiplomaManagementSystem.Application.Persistence.UserOption>()),
                _ => throw new InvalidOperationException(method.Name),
            });
        IDiplomaCommentQueries comments = WorkflowBoundaryTests.Stub.Make<IDiplomaCommentQueries>((_, _) =>
            Task.FromResult(new List<DiplomaComment>()));
        IEmployeeWorkloadLimitService workload = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((_, _) =>
            Task.FromResult<IReadOnlyList<ReviewerAssignmentOptionDto>>([]));
        IDiplomaDocumentService documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((_, _) =>
            Task.FromResult(new DiplomaDocumentsBundleDto([], null, null, null)));
        DiplomaDetailsAssembler assembler = new(users, null!, comments, documents, workload);
        DiplomaDetailsContext context = await assembler.LoadContextAsync(diploma, CancellationToken.None);
        Assert.Null(context.Student);
        Assert.Equal("?", context.StudyGroupName);
        Assert.Equal("Supervisor", context.SupervisorName);
        Assert.Equal("Reviewer", context.ReviewerName);
        Assert.Equal(active, context.SessionActive);
    }
}
