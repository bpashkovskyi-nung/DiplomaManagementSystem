using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DepartmentSessionScopeTests
{
    [Fact]
    public async Task ListDepartmentSessionsAsync_AccessDenied_DoesNotReadSessions()
    {
        Guid department = Guid.NewGuid();
        Guid employee = Guid.NewGuid();
        IDepartmentContext context = WorkflowBoundaryTests.Stub.Make<IDepartmentContext>((_, _) => (Guid?)department);
        IDepartmentAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDepartmentAuthorizationService.EnsureDepartmentEmployeeAccessAsync), method.Name);
            Assert.Equal(employee, args[0]);
            Assert.Equal(department, args[1]);
            return Task.FromException(new DomainException("denied"));
        });
        CurrentDepartmentResolver resolver = new(context, authorization, null!);
        DepartmentProgressReportService service = new(null!, resolver, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() => service.ListDepartmentSessionsAsync(employee));

        Assert.Equal("denied", error.Message);
    }
}
