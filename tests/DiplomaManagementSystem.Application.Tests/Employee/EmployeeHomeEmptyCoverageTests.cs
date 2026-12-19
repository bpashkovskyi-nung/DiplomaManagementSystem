using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class EmployeeHomeEmptyCoverageTests
{
    [Fact]
    public async Task GetHomeAsync_NoAssignments_ReturnsNoRoleCards()
    {
        Guid employee = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        IDepartmentAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>(
            (method, args) =>
            {
                Assert.Equal(nameof(IDepartmentAuthorizationService.EnsureDepartmentEmployeeAccessAsync), method.Name);
                Assert.Equal(employee, args[0]);
                Assert.Equal(department, args[1]);
                return Task.CompletedTask;
            });
        IEmployeeHomeQueries queries = WorkflowBoundaryTests.Stub.Make<IEmployeeHomeQueries>((method, args) =>
        {
            Assert.Equal(department, args[1]);
            return method.Name switch
            {
                nameof(IEmployeeHomeQueries.HasAnySupervisorDiplomasAsync) => Task.FromResult(false),
                nameof(IEmployeeHomeQueries.HasAnyReviewerDiplomasAsync) => Task.FromResult(false),
                _ => throw new InvalidOperationException(method.Name),
            };
        });
        IAnnualRoleQueries roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((_, _) =>
            Task.FromResult(new List<Guid>()));
        ISupervisorWorkflowService supervisor = WorkflowBoundaryTests.Stub.Make<ISupervisorWorkflowService>((method, _) =>
            method.Name switch
            {
                nameof(ISupervisorWorkflowService.GetPendingStudentsAsync) => Task.FromResult<IReadOnlyList<PendingStudentDto>>([]),
                nameof(ISupervisorWorkflowService.GetTopicReviewsAsync) => Task.FromResult<IReadOnlyList<TopicReviewItemDto>>([]),
                _ => throw new InvalidOperationException(method.Name),
            });
        IAdmissionReviewService admission = WorkflowBoundaryTests.Stub.Make<IAdmissionReviewService>((method, _) =>
            method.Name switch
            {
                nameof(IAdmissionReviewService.GetReviewerAssignmentsAsync) => Task.FromResult<IReadOnlyList<ReviewerAssignmentItemDto>>([]),
                nameof(IAdmissionReviewService.GetSupervisorFeedbackPendingAsync) => Task.FromResult<IReadOnlyList<PendingCheckpointItemDto>>([]),
                _ => throw new InvalidOperationException(method.Name),
            });
        EmployeeHomeService service = new(queries, roles, supervisor, null!, null!, null!, admission,
            new CurrentDepartmentResolver(new DepartmentContext(department), auth, null!));
        Assert.Empty((await service.GetHomeAsync(employee)).Roles);
    }

    private sealed class DepartmentContext(Guid id) : IDepartmentContext
    {
        public Guid? CurrentDepartmentId => id;
        public bool IsSuperAdminImpersonating => false;
    }
}
