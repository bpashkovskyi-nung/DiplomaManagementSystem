using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class AdmissionReviewBoundaryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetPending_NoAnnualRole_ReturnsEmptyWithoutQueryingDiplomas(bool antiPlagiarism)
    {
        Guid actor = Guid.NewGuid();
        using CancellationTokenSource cancellation = new();
        IAnnualRoleQueries roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(nameof(IAnnualRoleQueries.GetSessionIdsAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(antiPlagiarism ? AnnualRoleType.AntiPlagiarismOfficer : AnnualRoleType.FormattingReviewer, args[1]);
            Assert.Equal(cancellation.Token, args[2]);
            return Task.FromResult(new List<Guid>());
        });
        AdmissionReviewService service = new(null!, null!, null!, null!, roles, null!, null!, null!,
            null!, null!, null!, null!, null!);

        var result = antiPlagiarism
            ? await service.GetAntiPlagiarismPendingAsync(actor, cancellation.Token)
            : await service.GetFormattingReviewPendingAsync(actor, cancellation.Token);

        Assert.Empty(result);
    }

    [Fact]
    public async Task CompleteFormattingReviewAsync_MissingDiploma_RejectsBeforeAuthorization()
    {
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindWritableAsync), method.Name);
            Assert.True(Assert.IsType<DiplomaWritableCriteria>(args[0]).IncludeAdmissionAttempts);
            return Task.FromResult<Diploma?>(null);
        });
        AdmissionReviewService service = new(null!, null!, null!, queries, null!, null!, null!, null!,
            null!, null!, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.CompleteFormattingReviewAsync(Guid.NewGuid(),
                new CompleteCheckpointDto(Guid.NewGuid(), CheckpointOutcome.Approved, null)));

        Assert.Equal(AuthorizationMessages.DiplomaNotFound, error.Message);
    }

    [Fact]
    public async Task CompleteFormattingReviewAsync_AuthorizationDenied_DoesNotSaveOrNotify()
    {
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.FormattingReview),
        };
        diploma.DefenceSession.Id = diploma.DefenceSessionId;
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformAsync), method.Name);
            Assert.Equal(DiplomaAction.CompleteFormattingReview, args[2]);
            return Task.FromException(new UnauthorizedAccessException("denied"));
        });
        bool saved = false;
        db.SavingChanges += (_, _) => saved = true;
        AdmissionReviewService service = new(db, guard, authorization, queries, null!, null!, null!, null!,
            new AdmissionWorkflowService(), null!, null!, null!, null!);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CompleteFormattingReviewAsync(
            Guid.NewGuid(), new CompleteCheckpointDto(diploma.Id, CheckpointOutcome.Approved, null)));

        Assert.False(saved);
        Assert.Empty(diploma.AdmissionStepAttempts);
        Assert.Equal(AdmissionStep.FormattingReview, diploma.CurrentAdmissionStep);
    }
}
