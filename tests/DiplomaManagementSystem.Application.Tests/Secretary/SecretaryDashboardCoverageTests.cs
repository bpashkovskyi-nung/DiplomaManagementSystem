using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryDashboardCoverageTests
{
    [Fact]
    public async Task GetDashboardAsync_UnknownSession_DoesNotQueryDiplomas()
    {
        IDefenceSessionQueries sessions = WorkflowBoundaryTests.Stub.Make<IDefenceSessionQueries>((method, _) =>
            method.Name == nameof(IDefenceSessionQueries.FindSummaryAsync)
                ? Task.FromResult<DefenceSessionSummary?>(null)
                : throw new InvalidOperationException(method.Name));
        SecretaryDashboardService service = new(sessions, null!);
        Assert.Null(await service.GetDashboardAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetDashboardAsync_PendingAndUnassigned_CountsSeparateBuckets()
    {
        Guid sessionId = Guid.NewGuid();
        IDefenceSessionQueries sessions = WorkflowBoundaryTests.Stub.Make<IDefenceSessionQueries>((_, _) =>
            Task.FromResult<DefenceSessionSummary?>(new(sessionId, 2026, DefenceSessionType.Master, 1)));
        IDiplomaQueries diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.ListDashboardStatesForSessionAsync), method.Name);
            Assert.Equal(sessionId, args[0]);
            return Task.FromResult(new List<DiplomaDashboardState>
            {
                new(DiplomaLifecycleStatus.AwaitingSupervisor, null, SupervisorAssignmentStatus.Pending,
                    null, ReviewAssignmentStatus.NotAssigned, null),
                new(DiplomaLifecycleStatus.AwaitingSupervisor, null, SupervisorAssignmentStatus.Pending,
                    Guid.NewGuid(), ReviewAssignmentStatus.NotAssigned, null),
                new(DiplomaLifecycleStatus.AwaitingSupervisor, null, SupervisorAssignmentStatus.Rejected,
                    Guid.NewGuid(), ReviewAssignmentStatus.NotAssigned, null),
            });
        });
        var dashboard = await new SecretaryDashboardService(sessions, diplomas).GetDashboardAsync(sessionId);
        Assert.NotNull(dashboard);
        Assert.Equal(3, dashboard.TotalDiplomas);
        Assert.Equal(1, dashboard.Buckets.Single(bucket => bucket.UiStatusKey == SecretaryDashboardUiStatus.SupervisorNotSelected).Count);
        Assert.Equal(1, dashboard.Buckets.Single(bucket => bucket.UiStatusKey == SecretaryDashboardUiStatus.SupervisorPendingConfirmation).Count);
        Assert.Equal(1, dashboard.Buckets.Single(bucket => bucket.UiStatusKey == SecretaryDashboardUiStatus.SupervisorRejected).Count);
    }
}
