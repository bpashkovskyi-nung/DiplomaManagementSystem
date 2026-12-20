using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryActionBoundaryCoverageTests
{
    [Theory]
    [InlineData(CheckpointOutcome.Approved)]
    [InlineData(CheckpointOutcome.NotApproved)]
    public async Task OverrideAdmissionStepAsync_CurrentStep_RecordsOverrideAndPublishes(CheckpointOutcome outcome)
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            DefenceSessionId = session,
            DefenceSession = new DefenceSession { Id = session, Status = DefenceSessionStatus.Active },
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.SupervisorFeedback),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            SupervisorId = Guid.NewGuid()
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, args) =>
        {
            var criteria = Assert.IsType<DiplomaWritableCriteria>(args[0]);
            Assert.Equal(session, criteria.SessionId);
            return Task.FromResult<Diploma?>(diploma);
        });
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.OverrideAdmissionStep, args[2]);
            Assert.Equal(session, args[3]);
            return Task.CompletedTask;
        });
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        var audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            Assert.Equal("SecretaryOverrideAdmissionStep", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        var topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        var steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) => Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        var notify = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            var notification = Assert.IsType<DiplomaStatusNotification>(args[0]);
            Assert.Equal(DiplomaStatusNotificationKind.AdmissionCheckpointCompleted, notification.Kind);
            Assert.Equal(outcome == CheckpointOutcome.Approved, notification.CheckpointPassed);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        SecretaryDiplomaActionService service = new(db, guard, audit, auth, queries, null!, topics, steps,
            null!, null!, null!, null!, new AdmissionWorkflowService(),
            new DiplomaLifecycleService(new AdmissionReadinessService()), notify);

        await service.OverrideAdmissionStepAsync(actor, session,
            new OverrideAdmissionStepDto(diploma.Id, AdmissionStep.SupervisorFeedback, outcome, " reason "));

        var attempt = Assert.Single(db.DiplomaAdmissionStepAttempts);
        Assert.True(attempt.IsSecretaryOverride);
        Assert.Equal(outcome, attempt.Outcome);
        Assert.Equal("reason", attempt.Comment);
        Assert.Equal(actor, attempt.RecordedById);
        Assert.Contains("reason", Assert.Single(db.DiplomaComments).Body);
        Assert.Equal(outcome == CheckpointOutcome.NotApproved, diploma.AwaitingAdmissionCorrection);
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }

    [Theory]
    [InlineData(AdmissionStep.ReviewerAssignment)]
    [InlineData(AdmissionStep.FormattingReview)]
    public async Task OverrideAdmissionStepAsync_InvalidStep_RejectsBeforeSaving(AdmissionStep step)
    {
        Guid session = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = session,
            DefenceSession = new DefenceSession { Id = session },
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.SupervisorFeedback)
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        SecretaryDiplomaActionService service = new(db, guard, null!, auth, queries, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!);

        await Assert.ThrowsAsync<DomainException>(() => service.OverrideAdmissionStepAsync(Guid.NewGuid(), session,
            new OverrideAdmissionStepDto(diploma.Id, step, CheckpointOutcome.Approved, "reason")));
        Assert.Empty(db.DiplomaAdmissionStepAttempts);
        Assert.Empty(db.DiplomaComments);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmDefenceDateAsync_OnlyAvailableDate_SavesAfterAuthorization(bool available)
    {
        Guid session = Guid.NewGuid();
        DateOnly date = new(2026, 6, 15);
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = session,
            DefenceSession = new DefenceSession { Id = session, Status = DefenceSessionStatus.Active },
            AdmissionStatus = DiplomaAdmissionStatus.Admitted
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DefenceDateOptions.Add(new DefenceDateOption { Id = Guid.NewGuid(), DefenceSessionId = session, Date = available ? date : date.AddDays(1) });
        await db.SaveChangesAsync();
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.ConfirmDefenceDate, args[2]);
            effects.Add("authorize");
            return Task.CompletedTask;
        });
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        var audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) => { effects.Add("audit"); return Task.CompletedTask; });
        SecretaryDiplomaActionService service = new(db, guard, audit, auth, queries, null!, null!, null!,
            null!, null!, new DiplomaAdmissionService(), null!, null!, null!, null!);

        Task Act() => service.ConfirmDefenceDateAsync(Guid.NewGuid(), session, new ConfirmDefenceDateDto(diploma.Id, date));
        if (available)
        {
            await Act();
            Assert.Equal(date, diploma.DefenceDate);
            Assert.Equal(new[] { "authorize", "audit", "save" }, effects);
        }
        else
        {
            await Assert.ThrowsAsync<DomainException>(Act);
            Assert.Null(diploma.DefenceDate);
            Assert.Equal(new[] { "authorize" }, effects);
        }
    }
}
