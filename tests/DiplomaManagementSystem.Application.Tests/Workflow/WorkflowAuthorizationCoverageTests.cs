using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class WorkflowAuthorizationCoverageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HeadTopicReview_Denied_DoesNotLoadOrMutate(bool approve)
    {
        Guid actor = Guid.NewGuid();
        Guid version = Guid.NewGuid();
        DomainException denied = new("denied");
        IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformOnTopicVersionAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(version, args[1]);
            Assert.Equal(approve ? DiplomaAction.ApproveTopicAsDepartmentHead : DiplomaAction.RejectTopicAsDepartmentHead, args[2]);
            return Task.FromException(denied);
        });
        DepartmentHeadWorkflowService service = new(null!, null!, null!, null!, null!, null!, auth,
            null!, null!, null!, null!);
        Exception actual = approve
            ? await Assert.ThrowsAsync<DomainException>(() => service.ApproveTopicAsync(actor, new ApproveTopicDto(version, null)))
            : await Assert.ThrowsAsync<DomainException>(() => service.RejectTopicAsync(actor, new ReviewTopicDto(version, "reason")));
        Assert.Same(denied, actual);
    }

    [Fact]
    public async Task FormattingReview_MissingDiploma_RejectsBeforeAuthorization()
    {
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<DiplomaManagementSystem.Domain.Entities.Diploma?>(null));
        AdmissionReviewService service = new(null!, null!, null!, queries, null!, null!, null!, null!,
            null!, null!, null!, null!, null!);
        await Assert.ThrowsAsync<DomainException>(() => service.CompleteFormattingReviewAsync(
            Guid.NewGuid(), new CompleteCheckpointDto(Guid.NewGuid(), DiplomaManagementSystem.Domain.Enums.CheckpointOutcome.Approved, null)));
    }
}
