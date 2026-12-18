using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryDiplomaActionBoundaryTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task AssignReviewerAsync_RespectsEmployeeAndWorkloadBeforeWriting(bool active, bool limitReached)
    {
        Guid actor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            DefenceSessionId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { DepartmentId = department, Status = DefenceSessionStatus.Active },
            SupervisorId = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
        };
        diploma.DefenceSession.Id = diploma.DefenceSessionId;
        List<string> effects = [];
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindWritableAsync), method.Name);
            Assert.Equal(diploma.Id, Assert.IsType<DiplomaWritableCriteria>(args[0]).DiplomaId);
            return Task.FromResult<Diploma?>(diploma);
        });
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, args) =>
        {
            Assert.Same(diploma.DefenceSession, args[0]);
            return null;
        });
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(DiplomaAction.AssignReviewer, args[2]);
            return Task.CompletedTask;
        });
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) =>
        {
            Assert.Equal(nameof(IUserDisplayQueries.IsActiveDepartmentEmployeeAsync), method.Name);
            Assert.Equal(reviewer, args[0]);
            Assert.Equal(department, args[1]);
            return Task.FromResult(active);
        });
        IEmployeeWorkloadLimitService workload = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((method, args) =>
        {
            Assert.Equal(nameof(IEmployeeWorkloadLimitService.EnsureCanAssignReviewerAsync), method.Name);
            Assert.Equal(reviewer, args[0]);
            Assert.Equal(diploma.Id, args[1]);
            effects.Add("workload");
            if (limitReached)
            {
                throw new DomainException("Limit");
            }

            return Task.CompletedTask;
        });
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((method, args) =>
        {
            Assert.Equal(nameof(IAuditLogWriter.WriteAsync), method.Name);
            AuditLogEntry entry = Assert.IsType<AuditLogEntry>(args[0]);
            Assert.Equal("AssignReviewer", entry.Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .ConfigureWarnings(warnings => warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using ApplicationDbContext db = new(options);
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        db.SavingChanges += (_, _) => effects.Add("save");
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((method, _) =>
        {
            Assert.Equal(nameof(ITopicVersionQueries.GetLatestAsync), method.Name);
            return Task.FromResult<DiplomaTopicVersion?>(null);
        });
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((method, _) =>
        {
            Assert.Equal(nameof(IAdmissionStepQueries.ListForDiplomaAsync), method.Name);
            return Task.FromResult(new List<DiplomaAdmissionStepAttempt>());
        });
        IDiplomaStatusNotificationPublisher notifications = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaStatusNotificationPublisher.PublishAsync), method.Name);
            DiplomaStatusNotification notification = Assert.IsType<DiplomaStatusNotification>(args[0]);
            Assert.Equal(DiplomaStatusNotificationKind.ReviewerAssigned, notification.Kind);
            Assert.Equal(reviewer, notification.ReviewerId);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        SecretaryDiplomaActionService service = new(db, guard, audit, authorization, queries, users, topics, steps,
            workload, new ReviewerAssignmentService(), null!, null!, null!,
            new DiplomaLifecycleService(new AdmissionReadinessService()), notifications);
        Task operation = service.AssignReviewerAsync(actor, diploma.DefenceSessionId, new AssignReviewerDto(diploma.Id, reviewer));
        if (!active || limitReached)
        {
            await Assert.ThrowsAsync<DomainException>(() => operation);
            Assert.Null(diploma.ReviewerId);
            Assert.Equal(active ? new[] { "workload" } : Array.Empty<string>(), effects);
        }
        else
        {
            await operation;
            Assert.Equal(reviewer, diploma.ReviewerId);
            Assert.Equal(ReviewAssignmentStatus.Assigned, diploma.ReviewAssignmentStatus);
            Assert.Equal(new[] { "workload", "audit", "save", "notify" }, effects);
        }
    }
}
