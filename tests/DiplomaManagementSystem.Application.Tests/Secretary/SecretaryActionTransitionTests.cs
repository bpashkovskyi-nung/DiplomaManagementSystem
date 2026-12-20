using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryActionTransitionTests
{
    [Fact]
    public async Task OverrideSupervisorAsync_InactiveEmployee_PreservesAssignmentWithoutComments()
    {
        Guid sessionId = Guid.NewGuid();
        Guid supervisorId = Guid.NewGuid();
        Guid original = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = sessionId,
            SupervisorId = original,
            DefenceSession = new DefenceSession { Id = sessionId, DepartmentId = department },
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .ConfigureWarnings(warnings => warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.OverrideSupervisor, args[2]);
            return Task.CompletedTask;
        });
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, args) =>
        {
            Assert.Equal(supervisorId, args[0]);
            Assert.Equal(department, args[1]);
            return Task.FromResult(false);
        });
        SecretaryDiplomaActionService service = new(db, guard, null!, auth, queries, users, null!, null!,
            null!, null!, null!, null!, null!, null!, null!);

        await Assert.ThrowsAsync<DomainException>(() => service.OverrideSupervisorAsync(Guid.NewGuid(), sessionId,
            new OverrideSupervisorDto(diploma.Id, supervisorId, "Reason")));

        Assert.Equal(original, diploma.SupervisorId);
        Assert.Empty(db.DiplomaComments);
    }

    [Theory]
    [InlineData(AdmissionStep.ReviewerAssignment)]
    [InlineData(AdmissionStep.FormattingReview)]
    public async Task OverrideAdmissionStepAsync_InvalidOrNonCurrentStep_DoesNotRecordAttempt(AdmissionStep step)
    {
        Guid sessionId = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = sessionId,
            DefenceSession = new DefenceSession { Id = sessionId },
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.SupervisorFeedback),
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .ConfigureWarnings(warnings => warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, args) =>
        {
            DiplomaWritableCriteria criteria = Assert.IsType<DiplomaWritableCriteria>(args[0]);
            Assert.Equal(sessionId, criteria.SessionId);
            Assert.Equal(diploma.Id, criteria.DiplomaId);
            return Task.FromResult<Diploma?>(diploma);
        });
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.OverrideAdmissionStep, args[2]);
            return Task.CompletedTask;
        });
        SecretaryDiplomaActionService service = new(db, guard, null!, auth, queries, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!);

        await Assert.ThrowsAsync<DomainException>(() => service.OverrideAdmissionStepAsync(Guid.NewGuid(), sessionId,
            new OverrideAdmissionStepDto(diploma.Id, step, CheckpointOutcome.Approved, "Reason")));

        Assert.Empty(db.DiplomaAdmissionStepAttempts);
        Assert.Empty(db.DiplomaComments);
        Assert.Equal(AdmissionStep.SupervisorFeedback, diploma.CurrentAdmissionStep);
    }
}
