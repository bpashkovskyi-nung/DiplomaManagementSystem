using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class SupervisorRejectionCoverageTests
{
    [Fact]
    public async Task RejectStudentAsync_Denied_DoesNotLoadDiploma()
    {
        Guid supervisor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        DomainException denied = new("denied");
        IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(supervisor, args[0]);
            Assert.Equal(diploma, args[1]);
            Assert.Equal(DiplomaAction.RejectSupervisor, args[2]);
            return Task.FromException(denied);
        });
        SupervisorWorkflowService service = new(null!, null!, null!, null!, null!, null!, auth,
            null!, null!, null!, null!, null!, null!, null!);
        Assert.Same(denied, await Assert.ThrowsAsync<DomainException>(() =>
            service.RejectStudentAsync(supervisor, new SupervisorActionDto(diploma, "reason"))));
    }
}
