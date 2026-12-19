using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class HeadTopicStateBoundaryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Review_AlreadyApproved_RejectsBeforeAuditOrNotification(bool approve)
    {
        Guid actor = Guid.NewGuid();
        DiplomaTopicVersion version = new()
        {
            Id = Guid.NewGuid(),
            Status = TopicVersionStatus.Approved,
            Diploma = new Diploma { DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active } },
        };
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformOnTopicVersionAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(version.Id, args[1]);
            return Task.CompletedTask;
        });
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((method, _) =>
        {
            Assert.Equal(nameof(ITopicVersionQueries.FindWritableAsync), method.Name);
            return Task.FromResult<DiplomaTopicVersion?>(version);
        });
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        DepartmentHeadWorkflowService service = new(null!, null!, topics, null!, null!, guard, authorization,
            null!, null!, null!, null!);

        if (approve)
        {
            await Assert.ThrowsAsync<DomainException>(() => service.ApproveTopicAsync(actor, new ApproveTopicDto(version.Id, null)));
        }
        else
        {
            await Assert.ThrowsAsync<DomainException>(() => service.RejectTopicAsync(actor, new ReviewTopicDto(version.Id, "reason")));
        }

        Assert.Equal(TopicVersionStatus.Approved, version.Status);
    }

    [Fact]
    public async Task GetPendingTopics_NoAssignedSessions_ReturnsEmptyWithoutLoadingTopics()
    {
        Guid actor = Guid.NewGuid();
        IAnnualRoleQueries roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(nameof(IAnnualRoleQueries.GetSessionIdsAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(AnnualRoleType.DepartmentHead, args[1]);
            return Task.FromResult(new List<Guid>());
        });
        DepartmentHeadWorkflowService service = new(null!, roles, null!, null!, null!, null!, null!,
            null!, null!, null!, null!);

        Assert.Empty(await service.GetPendingTopicsAsync(actor));
    }
}
