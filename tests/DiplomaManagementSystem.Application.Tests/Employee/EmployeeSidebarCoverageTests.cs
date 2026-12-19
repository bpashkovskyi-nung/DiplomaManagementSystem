using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class EmployeeSidebarCoverageTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    public async Task GetSidebarAsync_Assignments_ShowOnlyRelevantRoleLinks(
        bool supervisor, bool reviewer, bool annual)
    {
        Guid employee = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        IDepartmentAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>(
            (method, args) =>
            {
                Assert.Equal(nameof(IDepartmentAuthorizationService.EnsureDepartmentEmployeeAccessAsync), method.Name);
                Assert.Equal(employee, args[0]);
                Assert.Equal(department, args[1]);
                return Task.CompletedTask;
            });
        CurrentDepartmentResolver resolver = new(new DepartmentContext(department), authorization, null!);
        IEmployeeHomeQueries queries = WorkflowBoundaryTests.Stub.Make<IEmployeeHomeQueries>((method, _) =>
            method.Name switch
            {
                nameof(IEmployeeHomeQueries.CountPendingSupervisorStudentsAsync) => Task.FromResult(0),
                nameof(IEmployeeHomeQueries.CountPendingSupervisorTopicsAsync) => Task.FromResult(0),
                nameof(IEmployeeHomeQueries.HasAnySupervisorDiplomasAsync) => Task.FromResult(supervisor),
                nameof(IEmployeeHomeQueries.CountPendingReviewerAssignmentsAsync) => Task.FromResult(0),
                nameof(IEmployeeHomeQueries.HasAnyReviewerDiplomasAsync) => Task.FromResult(reviewer),
                _ => throw new InvalidOperationException(method.Name),
            });
        IAnnualRoleQueries roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(nameof(IAnnualRoleQueries.GetSessionIdsAsync), method.Name);
            Assert.Equal(employee, args[0]);
            return Task.FromResult(annual ? new List<Guid> { Guid.NewGuid() } : new List<Guid>());
        });
        EmployeeHomeService service = new(queries, roles, null!, null!, null!, null!, null!, resolver);

        var result = await service.GetSidebarAsync(employee);
        Assert.Equal(supervisor ? 5 : 0, result.Roles.Count(role => role.Controller == "Supervisor"));
        Assert.Equal(reviewer ? 2 : 0, result.Roles.Count(role => role.Controller == "Reviewer"));
        Assert.Equal(annual ? 3 : 0, result.Roles.Count(role =>
            role.Controller is "DepartmentHead" or "AntiPlagiarism" or "FormattingReview"));
        Assert.All(result.Roles, role => Assert.Equal(0, role.PendingCount));
    }

    [Fact]
    public async Task GetSidebarAsync_AmbiguousDepartment_RejectsBeforeReadingQueues()
    {
        IDepartmentAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>(
            (method, _) => method.Name == nameof(IDepartmentAuthorizationService.GetEmployeeDepartmentIdsAsync)
                ? Task.FromResult<IReadOnlyList<Guid>>([Guid.NewGuid(), Guid.NewGuid()])
                : throw new InvalidOperationException(method.Name));
        CurrentDepartmentResolver resolver = new(new DepartmentContext(null), authorization, null!);
        EmployeeHomeService service = new(null!, null!, null!, null!, null!, null!, null!, resolver);
        await Assert.ThrowsAsync<DomainException>(() => service.GetSidebarAsync(Guid.NewGuid()));
    }

    private sealed class DepartmentContext(Guid? id) : IDepartmentContext
    {
        public Guid? CurrentDepartmentId => id;
        public bool IsSuperAdminImpersonating => false;
    }
}
