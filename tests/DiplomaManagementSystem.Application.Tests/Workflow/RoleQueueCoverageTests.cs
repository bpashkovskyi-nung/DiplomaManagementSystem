using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class RoleQueueCoverageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PendingCheckpoint_NoAssignedSessions_ReturnsEmpty(bool antiPlagiarism)
    {
        Guid actor = Guid.NewGuid();
        IAnnualRoleQueries roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(nameof(IAnnualRoleQueries.GetSessionIdsAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(antiPlagiarism ? AnnualRoleType.AntiPlagiarismOfficer : AnnualRoleType.FormattingReviewer, args[1]);
            return Task.FromResult(new List<Guid>());
        });
        AdmissionReviewService service = new(null!, null!, null!, null!, roles, null!, null!, null!,
            null!, null!, null!, null!, null!);
        var result = antiPlagiarism
            ? await service.GetAntiPlagiarismPendingAsync(actor)
            : await service.GetFormattingReviewPendingAsync(actor);
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetPendingTopicsAsync_NoDepartmentRole_ReturnsEmpty()
    {
        Guid actor = Guid.NewGuid();
        IAnnualRoleQueries roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((_, args) =>
        {
            Assert.Equal(actor, args[0]);
            Assert.Equal(AnnualRoleType.DepartmentHead, args[1]);
            return Task.FromResult(new List<Guid>());
        });
        DepartmentHeadWorkflowService service = new(null!, roles, null!, null!, null!, null!, null!,
            null!, null!, null!, null!);
        Assert.Empty(await service.GetPendingTopicsAsync(actor));
    }
}
