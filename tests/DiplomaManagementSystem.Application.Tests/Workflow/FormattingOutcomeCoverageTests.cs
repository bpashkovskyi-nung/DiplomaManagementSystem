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

public sealed class FormattingOutcomeCoverageTests
{
    [Theory]
    [InlineData("revise")]
    [InlineData(null)]
    public async Task CompleteFormattingReviewAsync_Rejected_RequiresReasonAndPreservesAttempt(string? reason)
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
                Id = Guid.NewGuid(), Step = AdmissionStep.SupervisorFeedback, Outcome = CheckpointOutcome.Approved
            }]
        };
        diploma.DefenceSession.Id = diploma.DefenceSessionId;
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) => { effects.Add("audit"); return Task.CompletedTask; });
        IDiplomaStatusNotificationPublisher notify = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            DiplomaStatusNotification message = Assert.IsType<DiplomaStatusNotification>(args[0]);
            Assert.False(message.CheckpointPassed);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        AdmissionReviewService service = new(db, guard, auth, queries, null!, null!, topics, null!,
            new AdmissionWorkflowService(), new DiplomaLifecycleService(new AdmissionReadinessService()), null!, audit, notify);
        Task action = service.CompleteFormattingReviewAsync(actor, new CompleteCheckpointDto(diploma.Id, CheckpointOutcome.NotApproved, reason));
        if (reason is null)
        {
            await Assert.ThrowsAsync<DomainException>(() => action);
            Assert.Empty(effects);
            return;
        }

        await action;
        DiplomaAdmissionStepAttempt attempt = Assert.Single(db.DiplomaAdmissionStepAttempts);
        Assert.Equal(reason, attempt.Comment);
        Assert.Equal(CheckpointOutcome.NotApproved, attempt.Outcome);
        Assert.True(diploma.AwaitingAdmissionCorrection);
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }
}
