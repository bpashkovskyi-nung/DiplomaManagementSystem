using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class AdmissionReviewTransitionTests
{
    [Fact]
    public async Task CompleteFormattingReviewAsync_ApprovedAfterFeedback_SavesAndNotifies()
    {
        Guid actor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.FormattingReview),
            AdmissionStepAttempts = [new DiplomaAdmissionStepAttempt
            {
                Id = Guid.NewGuid(), Step = AdmissionStep.SupervisorFeedback, Outcome = CheckpointOutcome.Approved,
            }],
        };
        diploma.DefenceSession.Id = diploma.DefenceSessionId;
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using ApplicationDbContext db = new(options);
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            Assert.Equal("CompleteAdmissionStep", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        IDiplomaStatusNotificationPublisher notifications = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            DiplomaStatusNotification notification = Assert.IsType<DiplomaStatusNotification>(args[0]);
            Assert.Equal(AdmissionStep.FormattingReview, notification.AdmissionStep);
            Assert.True(notification.CheckpointPassed);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        AdmissionReviewService service = new(db, guard, authorization, queries, null!, null!, topics, null!,
            new AdmissionWorkflowService(), new DiplomaLifecycleService(new AdmissionReadinessService()), null!, audit, notifications);

        await service.CompleteFormattingReviewAsync(actor, new CompleteCheckpointDto(diploma.Id, CheckpointOutcome.Approved, null));

        Assert.Contains(diploma.AdmissionStepAttempts, attempt => attempt.Step == AdmissionStep.FormattingReview && attempt.RecordedById == actor);
        Assert.Equal(AdmissionStep.AntiPlagiarismClearance, diploma.CurrentAdmissionStep);
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }

    [Fact]
    public async Task CompleteFormattingReviewAsync_SaveFails_DoesNotNotify()
    {
        Guid actor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.FormattingReview),
            AdmissionStepAttempts = [new DiplomaAdmissionStepAttempt
            {
                Id = Guid.NewGuid(), Step = AdmissionStep.SupervisorFeedback, Outcome = CheckpointOutcome.Approved,
            }],
        };
        diploma.DefenceSession.Id = diploma.DefenceSessionId;
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using ApplicationDbContext db = new(options);
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        List<string> effects = [];
        db.SavingChanges += (_, _) => { effects.Add("save"); throw new InvalidOperationException("save failed"); };
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            Assert.Equal("CompleteAdmissionStep", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        IDiplomaStatusNotificationPublisher notifications = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            DiplomaStatusNotification notification = Assert.IsType<DiplomaStatusNotification>(args[0]);
            Assert.Equal(AdmissionStep.FormattingReview, notification.AdmissionStep);
            Assert.True(notification.CheckpointPassed);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        AdmissionReviewService service = new(db, guard, authorization, queries, null!, null!, topics, null!,
            new AdmissionWorkflowService(), new DiplomaLifecycleService(new AdmissionReadinessService()), null!, audit, notifications);

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CompleteFormattingReviewAsync(actor, new CompleteCheckpointDto(diploma.Id, CheckpointOutcome.Approved, null)));

        Assert.Contains(diploma.AdmissionStepAttempts, attempt => attempt.Step == AdmissionStep.FormattingReview && attempt.RecordedById == actor);
        Assert.Equal(AdmissionStep.AntiPlagiarismClearance, diploma.CurrentAdmissionStep);
        Assert.Equal("save failed", error.Message);
        Assert.Equal(new[] { "audit", "save" }, effects);
    }

    [Theory]
    [InlineData(CheckpointOutcome.Approved)]
    public async Task CompleteAntiPlagiarismAsync_ApprovedWithoutDocument_RejectsBeforeAccess(CheckpointOutcome outcome)
    {
        AdmissionReviewService service = new(null!, null!, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.CompleteAntiPlagiarismAsync(Guid.NewGuid(), new CompleteCheckpointDto(Guid.NewGuid(), outcome, null), null));

        Assert.Contains("файл", error.Message);
    }

    [Fact]
    public async Task CompleteFormattingReviewAsync_WrongCurrentStep_RejectsWithoutSaving()
    {
        Guid actor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.SupervisorFeedback),
        };
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using ApplicationDbContext db = new(options);
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        bool saved = false;
        db.SavingChanges += (_, _) => saved = true;
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, _) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindWritableAsync), method.Name);
            return Task.FromResult<Diploma?>(diploma);
        });
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((method, _) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformAsync), method.Name);
            return Task.CompletedTask;
        });
        AdmissionReviewService service = new(db, guard, authorization, queries, null!, null!, null!, null!,
            new AdmissionWorkflowService(), null!, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.CompleteFormattingReviewAsync(actor, new CompleteCheckpointDto(diploma.Id, CheckpointOutcome.Approved, null)));

        Assert.Contains("current admission step", error.Message);
        Assert.False(saved);
        Assert.Empty(diploma.AdmissionStepAttempts);
        Assert.Equal(AdmissionStep.SupervisorFeedback, diploma.CurrentAdmissionStep);
    }
}
