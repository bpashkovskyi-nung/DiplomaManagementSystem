using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class SupervisorDefenceDateAuthorizationTests
{
    [Fact]
    public async Task RequestAsSupervisorAsync_Denied_DoesNotReadOrSavePreference()
    {
        Guid supervisor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformAsync), method.Name);
            Assert.Equal(supervisor, args[0]);
            Assert.Equal(diploma, args[1]);
            Assert.Equal(DiplomaAction.RequestDefenceDate, args[2]);
            return Task.FromException(new DomainException("denied"));
        });
        DefenceDateRequestService service = new(null!, null!, authorization, null!, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.RequestAsSupervisorAsync(supervisor, new RequestDefenceDateDto(diploma, Guid.NewGuid())));

        Assert.Equal("denied", error.Message);
    }
}
