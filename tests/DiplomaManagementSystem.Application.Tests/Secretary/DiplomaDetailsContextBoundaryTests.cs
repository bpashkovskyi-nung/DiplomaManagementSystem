using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class DiplomaDetailsContextBoundaryTests
{
    [Fact]
    public async Task LoadContextAsync_MissingUsersAndGroup_UsesFallbacksAndReadOnlyActions()
    {
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Guid author = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            SupervisorId = supervisor,
            ReviewerId = reviewer,
            DefenceSession = new DefenceSession { DepartmentId = department, Status = DefenceSessionStatus.Archived },
            AdmissionStepAttempts = [new DiplomaAdmissionStepAttempt { RecordedById = author }]
        };
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) => method.Name switch
        {
            nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(new Dictionary<Guid, ApplicationUser>
            {
                [student] = new() { Id = student, StudyGroupId = group, FullName = "Student" }
            }),
            nameof(IUserDisplayQueries.LoadFullNamesAsync) => Task.FromResult(new Dictionary<Guid, string>()),
            nameof(IUserDisplayQueries.LoadEmployeeOptionsForDepartmentAsync) when Equals(args[0], department) =>
                Task.FromResult(new List<UserOption> { new(supervisor, "Supervisor", "s@example.invalid") }),
            _ => throw new InvalidOperationException(method.Name)
        });
        var groups = WorkflowBoundaryTests.Stub.Make<IStudyGroupQueries>((_, args) =>
        {
            Assert.Equal(group, args[0]);
            return Task.FromResult<string?>(null);
        });
        var comments = WorkflowBoundaryTests.Stub.Make<IDiplomaCommentQueries>((_, _) =>
            Task.FromResult(new List<DiplomaComment> { new() { AuthorId = author, Body = "Note" } }));
        var docs = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((_, _) =>
            Task.FromResult(new DiplomaDocumentsBundleDto([], null, null, null)));
        var limits = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((_, args) =>
        {
            Assert.Equal(diploma.Id, args[0]);
            Assert.Equal(reviewer, args[1]);
            return Task.FromResult<IReadOnlyList<ReviewerAssignmentOptionDto>>([]);
        });
        DiplomaDetailsAssembler assembler = new(users, groups, comments, docs, limits);

        DiplomaDetailsContext context = await assembler.LoadContextAsync(diploma, CancellationToken.None);
        DiplomaDetailsHistory history = DiplomaDetailsAssembler.BuildHistory(context);
        DiplomaDetailsScreenParts screen = DiplomaDetailsAssembler.BuildReadOnlyScreenParts(context);
        var result = DiplomaDetailsAssembler.Assemble(Guid.NewGuid(), context, history, screen);

        Assert.False(context.SessionActive);
        Assert.Equal("?", context.StudyGroupName);
        Assert.Null(context.SupervisorName);
        Assert.Null(context.ReviewerName);
        Assert.Equal(supervisor, Assert.Single(context.EmployeePool).Id);
        Assert.Equal("—", Assert.Single(history.Comments).AuthorName);
        Assert.Equal("—", Assert.Single(history.AttemptHistory).RecordedByName);
        Assert.False(screen.Actions.CanAdmit);
        Assert.Equal(diploma.Id, result.Header.Id);
    }
}
