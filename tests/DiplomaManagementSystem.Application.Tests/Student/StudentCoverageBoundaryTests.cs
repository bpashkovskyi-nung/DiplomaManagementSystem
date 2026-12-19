using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class StudentCoverageBoundaryTests
{
    [Fact]
    public async Task SelectSupervisorAsync_InactiveEmployee_RejectsBeforeAssignment()
    {
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, _) =>
        {
            Assert.Equal(nameof(IUserDisplayQueries.IsActiveDepartmentEmployeeAsync), method.Name);
            return Task.FromResult(false);
        });
        StudentDiplomaService service = new(null!, queries, users, null!, null!, null!, null!, guard,
            null!, null!, null!, null!, null!, null!, null!, null!, null!);
        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.SelectSupervisorAsync(student, new SelectSupervisorDto(diploma.Id, supervisor)));
        Assert.Contains("not a valid employee", error.Message);
        Assert.Null(diploma.SupervisorId);
    }

    [Fact]
    public async Task SubmitTopicAsync_UnconfirmedSupervisor_RejectsBeforeReadingVersions()
    {
        Guid student = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        StudentDiplomaService service = new(null!, queries, null!, null!, null!, null!, null!, guard,
            null!, null!, null!, null!, null!, null!, null!, null!, null!);
        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.SubmitTopicAsync(student, new SubmitTopicDto(diploma.Id, "Topic")));
        Assert.Contains("Supervisor must be confirmed", error.Message);
        Assert.Empty(diploma.TopicVersions);
    }

    [Fact]
    public async Task SelectSupervisorAsync_CapacityExceeded_DoesNotAssign()
    {
        Guid student = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, _) => Task.FromResult(true));
        DomainException denied = new("capacity");
        IEmployeeWorkloadLimitService limits = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((_, _) => Task.FromException(denied));
        StudentDiplomaService service = new(null!, queries, users, null!, null!, null!, null!, guard,
            null!, null!, null!, null!, null!, null!, limits, null!, null!);
        Assert.Same(denied, await Assert.ThrowsAsync<DomainException>(() =>
            service.SelectSupervisorAsync(student, new SelectSupervisorDto(diploma.Id, Guid.NewGuid()))));
        Assert.Null(diploma.SupervisorId);
    }

    [Fact]
    public async Task UploadWorkAsync_StorageFailure_PropagatesOriginalError()
    {
        Guid student = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IOException failure = new("storage unavailable");
        IDiplomaDocumentService documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaDocumentService.UploadStudentWorkAsync), method.Name);
            Assert.Equal(student, args[0]);
            Assert.Equal(diploma, args[1]);
            return Task.FromException<DiplomaManagementSystem.Application.Documents.Dtos.DiplomaDocumentDto>(failure);
        });
        StudentDiplomaService service = new(null!, null!, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, documents, null!, null!, null!);
        var file = new DiplomaManagementSystem.Application.Storage.UploadFileContent(Stream.Null, "work.pdf", "application/pdf", 1);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => service.UploadWorkAsync(student, diploma, file)));
    }
}
