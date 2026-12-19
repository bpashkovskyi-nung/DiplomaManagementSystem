using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class HeadTopicDecisionCoverageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReviewTopicAsync_PendingHead_PersistsDecisionAndNotifies(bool approve)
    {
        Guid actor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active }
        };
        DiplomaTopicVersion version = new()
        {
            Id = Guid.NewGuid(),
            DiplomaId = diploma.Id,
            Diploma = diploma,
            Status = TopicVersionStatus.PendingHead,
            SupervisorReviewedById = diploma.SupervisorId,
            SupervisorReviewedAt = DateTimeOffset.UtcNow,
            Title = "Topic"
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((method, _) =>
            method.Name == nameof(ITopicVersionQueries.FindWritableAsync)
                ? Task.FromResult<DiplomaTopicVersion?>(version)
                : Task.FromResult<DiplomaTopicVersion?>(version));
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
            Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) => { effects.Add("audit"); return Task.CompletedTask; });
        IDiplomaStatusNotificationPublisher notify = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, _) => { effects.Add("notify"); return Task.CompletedTask; });
        DepartmentHeadWorkflowService service = new(db, null!, topics, steps, null!, guard, auth,
            new TopicReviewService(), new DiplomaLifecycleService(new AdmissionReadinessService()), audit, notify);
        if (approve)
        {
            await service.ApproveTopicAsync(actor, new ApproveTopicDto(version.Id, null));
        }
        else
        {
            await service.RejectTopicAsync(actor, new ReviewTopicDto(version.Id, " revise "));
        }

        Assert.Equal(approve ? TopicVersionStatus.Approved : TopicVersionStatus.Rejected, version.Status);
        Assert.Equal(actor, version.ReviewedById);
        Assert.Equal(approve ? null : "revise", version.RejectionReason);
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }
}
