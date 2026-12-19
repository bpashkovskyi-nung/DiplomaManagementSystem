using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class SupervisorDetailsScopeTests
{
    [Fact]
    public async Task GetDetailsAsync_NotVisibleToSupervisor_ReturnsNullWithoutLoadingContext()
    {
        Guid supervisor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindForSupervisorReadAsync), method.Name);
            Assert.Equal(supervisor, args[0]);
            Assert.Equal(diploma, args[1]);
            return Task.FromResult<Diploma?>(null);
        });
        SupervisorDiplomaDetailsService service = new(queries, null!);

        Assert.Null(await service.GetDetailsAsync(supervisor, diploma));
    }
}
