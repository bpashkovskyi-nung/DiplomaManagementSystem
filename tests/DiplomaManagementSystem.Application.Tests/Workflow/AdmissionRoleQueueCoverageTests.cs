using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class AdmissionRoleQueueCoverageTests
{
    [Theory]
    [InlineData(AnnualRoleType.AntiPlagiarismOfficer)]
    [InlineData(AnnualRoleType.FormattingReviewer)]
    public async Task GetPendingQueueAsync_NoAssignedSessions_ReturnsEmpty(AnnualRoleType role)
    {
        Guid employee = Guid.NewGuid();
        IAnnualRoleQueries roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(nameof(IAnnualRoleQueries.GetSessionIdsAsync), method.Name);
            Assert.Equal(employee, args[0]);
            Assert.Equal(role, args[1]);
            return Task.FromResult(new List<Guid>());
        });
        AdmissionReviewService service = new(null!, null!, null!, null!, roles, null!, null!, null!,
            null!, null!, null!, null!, null!);
        var pending = role == AnnualRoleType.AntiPlagiarismOfficer
            ? await service.GetAntiPlagiarismPendingAsync(employee)
            : await service.GetFormattingReviewPendingAsync(employee);
        Assert.Empty(pending);
    }
}
