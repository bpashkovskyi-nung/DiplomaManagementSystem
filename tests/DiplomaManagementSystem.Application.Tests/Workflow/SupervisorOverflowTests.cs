using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class SupervisorOverflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmStudentAsync_GroupFull_RejectsOnlyReturnedPendingApplications(bool commitFails)
    {
        Guid supervisor = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Diploma CreatePending() => new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        Diploma confirmed = CreatePending();
        Diploma overflow = CreatePending();
        Diploma unrelated = CreatePending();
        List<string> effects = [];
        using CommentsContext context = new(new DbContextOptionsBuilder<CommentsContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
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
        IEmployeeWorkloadLimitService workload = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((method, _) =>
            method.Name switch
            {
                nameof(IEmployeeWorkloadLimitService.EnsureCanAssignSupervisorAsync) => Task.CompletedTask,
                nameof(IEmployeeWorkloadLimitService.GetStudyGroupIdForDiplomaAsync) => Task.FromResult<Guid?>(group),
                nameof(IEmployeeWorkloadLimitService.IsSupervisorLimitFullAsync) => Task.FromResult(true),
                _ => throw new InvalidOperationException(method.Name),
            });
        IApplicationDbContext db = WorkflowBoundaryTests.Stub.Make<IApplicationDbContext>((method, _) =>
        {
            if (method.Name == "get_DiplomaComments")
            {
                return context.Comments;
            }

            Assert.Equal(nameof(IApplicationDbContext.SaveChangesAsync), method.Name);
            effects.Add("save");
            return Task.FromResult(1);
        }, () => new RecordingTransaction(effects, commitFails));
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            effects.Add(Assert.IsType<AuditLogEntry>(args[0]).Action);
            return Task.CompletedTask;
        });
        IDiplomaStatusNotificationPublisher publisher = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            DiplomaStatusNotification notification = Assert.IsType<DiplomaStatusNotification>(args[0]);
            effects.Add(notification.Kind.ToString());
            return Task.CompletedTask;
        });
        SupervisorWorkflowService service = new(db, queries,
            WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null)),
            WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) => Task.FromResult(new List<DiplomaAdmissionStepAttempt>())),
            null!, WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null),
            WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask),
            workload, new SupervisorConfirmationService(), null!, null!,
            new DiplomaLifecycleService(new AdmissionReadinessService()), audit, publisher);

        if (commitFails)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConfirmStudentAsync(supervisor, confirmed.Id));
            Assert.Equal(new[] { "ConfirmSupervisor", "save", "AutoRejectSupervisorOverflow", "save", "commit", "dispose" }, effects);
            return;
        }

        await service.ConfirmStudentAsync(supervisor, confirmed.Id);

        Assert.Equal(SupervisorAssignmentStatus.Confirmed, confirmed.SupervisorAssignmentStatus);
        Assert.Equal(SupervisorAssignmentStatus.Rejected, overflow.SupervisorAssignmentStatus);
        Assert.Equal(SupervisorAssignmentStatus.Pending, unrelated.SupervisorAssignmentStatus);
        Assert.Equal(overflow.Id, Assert.Single(context.Comments.Local).DiplomaId);
        Assert.Equal(new[] { "ConfirmSupervisor", "save", "AutoRejectSupervisorOverflow", "save", "commit", "dispose", "SupervisorConfirmed", "SupervisorRejected" }, effects);
    }

    private sealed class CommentsContext(DbContextOptions<CommentsContext> options) : DbContext(options)
    {
        public DbSet<DiplomaComment> Comments => Set<DiplomaComment>();
    }
    private sealed class RecordingTransaction(List<string> effects, bool fail) : IApplicationDbTransaction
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
