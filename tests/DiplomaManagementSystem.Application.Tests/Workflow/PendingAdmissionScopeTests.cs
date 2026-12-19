using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class PendingAdmissionScopeTests
{
    [Theory]
    [InlineData(AdmissionStep.SupervisorFeedback)]
    [InlineData(AdmissionStep.AntiPlagiarismClearance)]
    [InlineData(AdmissionStep.FormattingReview)]
    public async Task Pending_CompletedAttempt_ExcludesFromQueue(AdmissionStep step)
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Diploma completed = new()
        {
            Id = Guid.NewGuid(),
            SupervisorId = actor,
            DefenceSessionId = session,
            AdmissionStepAttempts = [new DiplomaAdmissionStepAttempt { Step = step, Outcome = CheckpointOutcome.Approved }],
        };
        var roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((_, args) =>
        {
            Assert.Equal(actor, args[0]);
            Assert.Equal(step == AdmissionStep.AntiPlagiarismClearance
                ? AnnualRoleType.AntiPlagiarismOfficer : AnnualRoleType.FormattingReviewer, args[1]);
            return Task.FromResult(new List<Guid> { session });
        });
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, args) =>
        {
            Assert.Equal(step, args[0]);
            var filter = Assert.IsType<Func<IQueryable<Diploma>, IQueryable<Diploma>>>(args[1]);
            Assert.Single(filter(new[] { completed }.AsQueryable()));
            return Task.FromResult(new List<Diploma> { completed });
        });
        var documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((_, args) =>
        {
            Assert.Empty(Assert.IsAssignableFrom<IReadOnlyCollection<Guid>>(args[0]));
            return Task.FromResult<IReadOnlyDictionary<Guid, DiplomaDocumentDto>>(new Dictionary<Guid, DiplomaDocumentDto>());
        });
        AdmissionReviewService service = new(null!, null!, null!, queries, roles, null!, null!, null!,
            null!, null!, documents, null!, null!);

        var result = step switch
        {
            AdmissionStep.SupervisorFeedback => await service.GetSupervisorFeedbackPendingAsync(actor),
            AdmissionStep.AntiPlagiarismClearance => await service.GetAntiPlagiarismPendingAsync(actor),
            _ => await service.GetFormattingReviewPendingAsync(actor),
        };

        Assert.Empty(result);
    }
}
