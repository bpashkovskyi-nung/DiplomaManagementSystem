using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DepartmentDiplomaAccessMatrixTests
{
    [Theory]
    [InlineData("superadmin", DefenceSessionStatus.Active, DiplomaLifecycleStatus.WorkInProgressByStudent, true, false)]
    [InlineData("employee", DefenceSessionStatus.Active, DiplomaLifecycleStatus.WorkInProgressByStudent, false, true)]
    [InlineData("admin", DefenceSessionStatus.Active, DiplomaLifecycleStatus.WorkInProgressByStudent, false, false)]
    [InlineData("secretary", DefenceSessionStatus.Active, DiplomaLifecycleStatus.WorkInProgressByStudent, false, false)]
    [InlineData("activeSupervisor", DefenceSessionStatus.Active, DiplomaLifecycleStatus.WorkInProgressByStudent, true, false)]
    [InlineData("supervisor", DefenceSessionStatus.Active, DiplomaLifecycleStatus.Admitted, false, false)]
    [InlineData("reviewer", DefenceSessionStatus.Active, DiplomaLifecycleStatus.WorkInProgressByStudent, false, true)]
    [InlineData("reviewer", DefenceSessionStatus.Archived, DiplomaLifecycleStatus.WorkInProgressByStudent, false, false)]
    public async Task GetTimelineAsync_AllowedByScopedRole_ReturnsOnlyAssignedActiveUploadActions(
        string role, DefenceSessionStatus sessionStatus, DiplomaLifecycleStatus admissionStatus,
        bool supervisorUpload, bool reviewerUpload)
    {
        Guid department = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        Guid actor = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        Guid supervisor = role is "superadmin" or "supervisor" or "activeSupervisor" ? actor : Guid.NewGuid();
        Guid reviewer = role is "employee" or "reviewer" ? actor : Guid.NewGuid();

        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Diplomas.Add(new Diploma
        {
            Id = diploma,
            StudentId = student,
            SupervisorId = supervisor,
            ReviewerId = reviewer,
            LifecycleStatus = admissionStatus,
            DefenceSession = new DefenceSession { Id = session, DepartmentId = department, Status = sessionStatus },
        });
        await db.SaveChangesAsync();

        var authorization = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>((method, args) =>
        {
            Assert.Equal(actor, args[0]);
            return method.Name switch
            {
                nameof(IDepartmentAuthorizationService.IsSuperAdminAsync) => Task.FromResult(role == "superadmin"),
                nameof(IDepartmentAuthorizationService.GetAdminDepartmentIdsAsync) =>
                    Task.FromResult<IReadOnlyList<Guid>>(role == "admin" ? [department] : [Guid.NewGuid()]),
                _ => throw new InvalidOperationException(method.Name),
            };
        });
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) => method.Name switch
        {
            nameof(IUserDisplayQueries.IsActiveDepartmentEmployeeAsync) => CheckEmployee(args),
            nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(new Dictionary<Guid, ApplicationUser>
            {
                [student] = new() { Id = student, FullName = "Student", Email = "student@example.invalid" },
                [supervisor] = new() { Id = supervisor, FullName = "Supervisor" },
                [reviewer] = new() { Id = reviewer, FullName = "Reviewer" },
            }),
            nameof(IUserDisplayQueries.LoadStudentDisplaysAsync) => Task.FromResult(
                new Dictionary<Guid, StudentDisplayInfo> { [student] = new("Student", "Group") }),
            nameof(IUserDisplayQueries.LoadFullNamesAsync) => Task.FromResult(new Dictionary<Guid, string>()),
            _ => throw new InvalidOperationException(method.Name),
        });
        Task<bool> CheckEmployee(object?[] args)
        {
            Assert.Equal(actor, args[0]);
            Assert.Equal(department, args[1]);
            return Task.FromResult(role is "employee" or "reviewer" or "supervisor" or "activeSupervisor");
        }

        var secretary = WorkflowBoundaryTests.Stub.Make<ISecretaryAccessService>((method, args) =>
        {
            Assert.Equal(nameof(ISecretaryAccessService.CanAccessSessionAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(session, args[1]);
            return Task.FromResult(role == "secretary");
        });
        var comments = WorkflowBoundaryTests.Stub.Make<IDiplomaCommentQueries>((_, _) =>
            Task.FromResult(new List<DiplomaComment>()));
        var documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((_, args) =>
        {
            Assert.Equal(diploma, args[0]);
            return Task.FromResult(new DiplomaDocumentsBundleDto([], null, null, null));
        });

        var result = await new DepartmentDiplomaReadService(db, users, comments, documents, authorization, secretary)
            .GetTimelineAsync(actor, diploma);

        Assert.NotNull(result);
        Assert.Equal(diploma, result.Id);
        Assert.Equal(session, result.DefenceSessionId);
        Assert.Equal("Student", result.StudentFullName);
        Assert.Equal("student@example.invalid", result.StudentEmail);
        Assert.Equal("Group", result.StudyGroupName);
        Assert.NotNull(result.Documents);
        Assert.Equal(supervisorUpload, result.CanUploadSupervisorFeedback);
        Assert.Equal(reviewerUpload, result.CanUploadExternalReview);
    }
}
