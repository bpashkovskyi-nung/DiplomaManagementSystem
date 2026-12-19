using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class EmployeeHomeRoleCountsTests
{
    [Fact]
    public async Task GetHomeAsync_MultipleRoles_UsesRespectivePendingQueues()
    {
        Guid employee = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        IDepartmentAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>(
            (_, _) => Task.CompletedTask);
        IEmployeeHomeQueries queries = WorkflowBoundaryTests.Stub.Make<IEmployeeHomeQueries>((_, _) => false);
        IAnnualRoleQueries roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((_, _) =>
            Task.FromResult(new List<Guid> { Guid.NewGuid() }));
        ISupervisorWorkflowService supervisor = WorkflowBoundaryTests.Stub.Make<ISupervisorWorkflowService>((method, _) =>
            method.Name switch
            {
                nameof(ISupervisorWorkflowService.GetPendingStudentsAsync) => Task.FromResult<IReadOnlyList<PendingStudentDto>>(
                    [new(Guid.NewGuid(), "Student", "Group", DateTimeOffset.UnixEpoch)]),
                nameof(ISupervisorWorkflowService.GetTopicReviewsAsync) => Task.FromResult<IReadOnlyList<TopicReviewItemDto>>([]),
                _ => throw new InvalidOperationException(method.Name),
            });
        ISupervisorDiplomaListService students = WorkflowBoundaryTests.Stub.Make<ISupervisorDiplomaListService>((_, args) =>
        {
            var filter = (DiplomaManagementSystem.Application.Secretary.Dtos.DiplomaListFilterDto)args[1]!;
            return Task.FromResult(new SupervisorDiplomaListPageDto([], filter, []));
        });
        IReviewerDiplomaListService reviews = WorkflowBoundaryTests.Stub.Make<IReviewerDiplomaListService>((_, args) =>
        {
            var filter = (DiplomaManagementSystem.Application.Secretary.Dtos.DiplomaListFilterDto)args[1]!;
            return Task.FromResult(new ReviewerDiplomaListPageDto([], filter, []));
        });
        IDepartmentHeadWorkflowService head = WorkflowBoundaryTests.Stub.Make<IDepartmentHeadWorkflowService>((method, _) =>
            method.Name == nameof(IDepartmentHeadWorkflowService.GetPendingTopicsAsync)
                ? Task.FromResult<IReadOnlyList<TopicReviewItemDto>>([])
                : throw new InvalidOperationException(method.Name));
        IAdmissionReviewService admission = WorkflowBoundaryTests.Stub.Make<IAdmissionReviewService>((method, _) =>
            method.Name switch
            {
                nameof(IAdmissionReviewService.GetReviewerAssignmentsAsync) => Task.FromResult<IReadOnlyList<ReviewerAssignmentItemDto>>(
                    [new(Guid.NewGuid(), "Student", "Group", "Topic", ReviewAssignmentStatus.Assigned)]),
                nameof(IAdmissionReviewService.GetSupervisorFeedbackPendingAsync) or
                    nameof(IAdmissionReviewService.GetAntiPlagiarismPendingAsync) or
                    nameof(IAdmissionReviewService.GetFormattingReviewPendingAsync) =>
                    Task.FromResult<IReadOnlyList<PendingCheckpointItemDto>>([]),
                _ => throw new InvalidOperationException(method.Name),
            });
        EmployeeHomeService service = new(queries, roles, supervisor, students, reviews, head, admission,
            new CurrentDepartmentResolver(new DepartmentContext(department), auth, null!));
        var home = await service.GetHomeAsync(employee);
        Assert.Equal(1, home.Roles.Single(role => role.RoleKey == "SupervisorPendingStudents").PendingCount);
        Assert.Equal(1, home.Roles.Single(role => role.RoleKey == "Reviewer").PendingCount);
        Assert.Contains(home.Roles, role => role.RoleKey == "DepartmentHead");
        Assert.Contains(home.Roles, role => role.RoleKey == "AntiPlagiarism");
        Assert.Contains(home.Roles, role => role.RoleKey == "FormattingReview");
    }

    private sealed class DepartmentContext(Guid id) : IDepartmentContext
    {
        public Guid? CurrentDepartmentId => id;
        public bool IsSuperAdminImpersonating => false;
    }
}
