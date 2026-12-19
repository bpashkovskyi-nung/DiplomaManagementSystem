using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class SupervisorOverflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmStudentAsync_LimitReached_NotifiesOnlyAfterSuccessfulCommit(bool commitFails)
    {
        Guid supervisor = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Diploma confirmed = CreatePending(supervisor);
        Diploma overflow = CreatePending(supervisor);
        Diploma unrelated = CreatePending(supervisor);
        List<string> effects = [];
        List<AuditLogEntry> audits = [];
        List<DiplomaStatusNotification> notices = [];
        using ApplicationDbContext store = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        IApplicationDbContext db = WorkflowBoundaryTests.Stub.Make<IApplicationDbContext>((method, _) =>
        {
            if (method.Name == "get_DiplomaComments")
            {
                return store.DiplomaComments;
            }

            Assert.Equal(nameof(IApplicationDbContext.SaveChangesAsync), method.Name);
            effects.Add("save");
            return Task.FromResult(1);
        }, () => new Transaction(effects, commitFails));
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            if (method.Name == nameof(IDiplomaQueries.FindWritableAsync))
            {
                return Task.FromResult<Diploma?>(confirmed);
            }

            Assert.Equal(nameof(IDiplomaQueries.ListPendingSupervisorStudentsForStudyGroupWritableAsync), method.Name);
            Assert.Equal(supervisor, args[0]);
            Assert.Equal(group, args[1]);
            Assert.Equal(confirmed.Id, args[2]);
            return Task.FromResult(new List<Diploma> { overflow });
        });
        IEmployeeWorkloadLimitService workload = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((method, _) => method.Name switch
        {
            nameof(IEmployeeWorkloadLimitService.EnsureCanAssignSupervisorAsync) => Task.CompletedTask,
            nameof(IEmployeeWorkloadLimitService.GetStudyGroupIdForDiplomaAsync) => Task.FromResult<Guid?>(group),
            nameof(IEmployeeWorkloadLimitService.IsSupervisorLimitFullAsync) => Task.FromResult(true),
            _ => throw new InvalidOperationException(method.Name),
        });
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) => Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            audits.Add(Assert.IsType<AuditLogEntry>(args[0]));
            return Task.CompletedTask;
        });
        IDiplomaStatusNotificationPublisher notifications = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            Assert.Contains("commit", effects);
            notices.Add(Assert.IsType<DiplomaStatusNotification>(args[0]));
            return Task.CompletedTask;
        });
        SupervisorWorkflowService service = new(db, queries, topics, steps, null!, guard, authorization,
            workload, new SupervisorConfirmationService(), null!, null!,
            new DiplomaLifecycleService(new AdmissionReadinessService()), audit, notifications);

        if (commitFails)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConfirmStudentAsync(supervisor, confirmed.Id));
            Assert.Empty(notices);
            Assert.Equal(SupervisorAssignmentStatus.Pending, unrelated.SupervisorAssignmentStatus);
            Assert.Equal(new[] { "save", "save", "commit", "dispose" }, effects);
            return;
        }

        await service.ConfirmStudentAsync(supervisor, confirmed.Id);
        Assert.Equal(SupervisorAssignmentStatus.Pending, unrelated.SupervisorAssignmentStatus);

        Assert.Equal(SupervisorAssignmentStatus.Confirmed, confirmed.SupervisorAssignmentStatus);
        Assert.Equal(SupervisorAssignmentStatus.Rejected, overflow.SupervisorAssignmentStatus);
        DiplomaComment comment = Assert.Single(store.DiplomaComments.Local);
        Assert.Equal(overflow.Id, comment.DiplomaId);
        Assert.Equal(supervisor, comment.AuthorId);
        Assert.Equal(EmployeeWorkloadLimitMessages.SupervisorAutoRejectedDueToLimit, comment.Body);
        Assert.Equal(new[] { "ConfirmSupervisor", "AutoRejectSupervisorOverflow" }, audits.Select(x => x.Action));
        Assert.Equal(new[] { DiplomaStatusNotificationKind.SupervisorConfirmed, DiplomaStatusNotificationKind.SupervisorRejected }, notices.Select(x => x.Kind));
        Assert.Equal(overflow.Id, notices[1].DiplomaId);
        Assert.Equal(new[] { "save", "save", "commit", "dispose" }, effects);
    }

    private static Diploma CreatePending(Guid supervisor) => new()
    {
        Id = Guid.NewGuid(),
        StudentId = Guid.NewGuid(),
        DefenceSessionId = Guid.NewGuid(),
        SupervisorId = supervisor,
        SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
        DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
    };

    private sealed class Transaction(List<string> effects, bool fail) : IApplicationDbTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            effects.Add("commit");
            return fail ? Task.FromException(new InvalidOperationException("commit failed")) : Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            effects.Add("dispose");
            return ValueTask.CompletedTask;
        }
    }
}
