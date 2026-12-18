using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class SupervisorWorkflowTransitionTests
{
    [Fact]
    public async Task ConfirmStudentAsync_CapacityAvailable_SavesAndNotifiesWithoutRejectingOthers()
    {
        Guid supervisor = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        List<string> effects = [];
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.ConfirmSupervisor, args[2]);
            return Task.CompletedTask;
        });
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IEmployeeWorkloadLimitService workload = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((method, args) =>
        {
            switch (method.Name)
            {
                case nameof(IEmployeeWorkloadLimitService.EnsureCanAssignSupervisorAsync):
                    Assert.Equal(supervisor, args[0]);
                    return Task.CompletedTask;
                case nameof(IEmployeeWorkloadLimitService.GetStudyGroupIdForDiplomaAsync):
                    return Task.FromResult<Guid?>(group);
                case nameof(IEmployeeWorkloadLimitService.IsSupervisorLimitFullAsync):
                    Assert.Equal(group, args[0]);
                    Assert.Equal(supervisor, args[1]);
                    return Task.FromResult(false);
                default:
                    throw new InvalidOperationException(method.Name);
            }
        });
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
            Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        IApplicationDbContext db = WorkflowBoundaryTests.Stub.Make<IApplicationDbContext>((method, _) =>
        {
            Assert.Equal(nameof(IApplicationDbContext.SaveChangesAsync), method.Name);
            effects.Add("save");
            return Task.FromResult(1);
        }, () => new RecordingTransaction(effects));
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            Assert.Equal("ConfirmSupervisor", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        IDiplomaStatusNotificationPublisher publisher = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            Assert.Equal(DiplomaStatusNotificationKind.SupervisorConfirmed, Assert.IsType<DiplomaStatusNotification>(args[0]).Kind);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        SupervisorWorkflowService service = new(db, queries, topics, steps, null!, guard, authorization,
            workload, new SupervisorConfirmationService(), null!, null!,
            new DiplomaLifecycleService(new AdmissionReadinessService()), audit, publisher);

        await service.ConfirmStudentAsync(supervisor, diploma.Id);

        Assert.Equal(SupervisorAssignmentStatus.Confirmed, diploma.SupervisorAssignmentStatus);
        Assert.Equal(DiplomaLifecycleStatus.SupervisorConfirmed, diploma.LifecycleStatus);
        Assert.Equal(new[] { "audit", "save", "commit", "dispose", "notify" }, effects);
    }

    [Fact]
    public async Task ConfirmStudentAsync_CommitFails_DoesNotNotify()
    {
        Guid supervisor = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        List<string> effects = [];
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.ConfirmSupervisor, args[2]);
            return Task.CompletedTask;
        });
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IEmployeeWorkloadLimitService workload = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((method, args) =>
        {
            switch (method.Name)
            {
                case nameof(IEmployeeWorkloadLimitService.EnsureCanAssignSupervisorAsync):
                    Assert.Equal(supervisor, args[0]);
                    return Task.CompletedTask;
                case nameof(IEmployeeWorkloadLimitService.GetStudyGroupIdForDiplomaAsync):
                    return Task.FromResult<Guid?>(group);
                case nameof(IEmployeeWorkloadLimitService.IsSupervisorLimitFullAsync):
                    Assert.Equal(group, args[0]);
                    Assert.Equal(supervisor, args[1]);
                    return Task.FromResult(false);
                default:
                    throw new InvalidOperationException(method.Name);
            }
        });
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
            Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        IApplicationDbContext db = WorkflowBoundaryTests.Stub.Make<IApplicationDbContext>((method, _) =>
        {
            Assert.Equal(nameof(IApplicationDbContext.SaveChangesAsync), method.Name);
            effects.Add("save");
            return Task.FromResult(1);
        }, () => new RecordingTransaction(effects, true));
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            Assert.Equal("ConfirmSupervisor", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        IDiplomaStatusNotificationPublisher publisher = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            Assert.Equal(DiplomaStatusNotificationKind.SupervisorConfirmed, Assert.IsType<DiplomaStatusNotification>(args[0]).Kind);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        SupervisorWorkflowService service = new(db, queries, topics, steps, null!, guard, authorization,
            workload, new SupervisorConfirmationService(), null!, null!,
            new DiplomaLifecycleService(new AdmissionReadinessService()), audit, publisher);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConfirmStudentAsync(supervisor, diploma.Id));

        Assert.Equal(SupervisorAssignmentStatus.Confirmed, diploma.SupervisorAssignmentStatus);
        Assert.Equal(DiplomaLifecycleStatus.SupervisorConfirmed, diploma.LifecycleStatus);
        Assert.Equal(new[] { "audit", "save", "commit", "dispose" }, effects);
    }

    [Fact]
    public async Task RejectStudentAsync_PendingAssignment_SavesThenNotifies()
    {
        Guid supervisor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        List<string> effects = [];
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.RejectSupervisor, args[2]);
            return Task.CompletedTask;
        });
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
            Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        IApplicationDbContext db = WorkflowBoundaryTests.Stub.Make<IApplicationDbContext>((method, _) =>
        {
            Assert.Equal(nameof(IApplicationDbContext.SaveChangesAsync), method.Name);
            effects.Add("save");
            return Task.FromResult(1);
        });
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            Assert.Equal("RejectSupervisor", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        IDiplomaStatusNotificationPublisher publisher = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            DiplomaStatusNotification notification = Assert.IsType<DiplomaStatusNotification>(args[0]);
            Assert.Equal(DiplomaStatusNotificationKind.SupervisorRejected, notification.Kind);
            Assert.Null(notification.Detail);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        SupervisorWorkflowService service = new(db, queries, topics, steps, null!, guard, authorization,
            null!, new SupervisorConfirmationService(), null!, null!,
            new DiplomaLifecycleService(new AdmissionReadinessService()), audit, publisher);

        await service.RejectStudentAsync(supervisor, new SupervisorActionDto(diploma.Id, null));

        Assert.Equal(SupervisorAssignmentStatus.Rejected, diploma.SupervisorAssignmentStatus);
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmStudentAsync_BlockedByArchiveOrCapacity_PreservesPendingAssignment(bool archived)
    {
        Guid supervisor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
            DefenceSession = new DefenceSession { Status = archived ? DefenceSessionStatus.Archived : DefenceSessionStatus.Active },
        };
        List<string> effects = [];
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.ConfirmSupervisor, args[2]);
            effects.Add("authorize");
            return Task.CompletedTask;
        });
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) =>
        {
            effects.Add("archive");
            if (archived)
            {
                throw new DomainException("archived");
            }
            return null;
        });
        IEmployeeWorkloadLimitService workload = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((method, args) =>
        {
            Assert.Equal(nameof(IEmployeeWorkloadLimitService.EnsureCanAssignSupervisorAsync), method.Name);
            Assert.Equal(supervisor, args[0]);
            Assert.Equal(diploma.Id, args[1]);
            effects.Add("capacity");
            throw new DomainException("capacity");
        });
        SupervisorWorkflowService service = new(WorkflowBoundaryTests.TransactionContext(), queries, null!, null!, null!, guard, authorization,
            workload, new SupervisorConfirmationService(), null!, null!, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() => service.ConfirmStudentAsync(supervisor, diploma.Id));

        Assert.Equal(archived ? "archived" : "capacity", error.Message);
        Assert.Equal(SupervisorAssignmentStatus.Pending, diploma.SupervisorAssignmentStatus);
        Assert.Equal(archived ? new[] { "authorize", "archive" } : new[] { "authorize", "archive", "capacity" }, effects);
    }

    [Fact]
    public async Task RejectStudentAsync_AlreadyConfirmed_PreservesAssignmentWithoutCommentOrSave()
    {
        Guid supervisor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.RejectSupervisor, args[2]);
            return Task.CompletedTask;
        });
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        SupervisorWorkflowService service = new(WorkflowBoundaryTests.TransactionContext(), queries, null!, null!, null!, guard, authorization,
            null!, new SupervisorConfirmationService(), null!, null!, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.RejectStudentAsync(supervisor, new SupervisorActionDto(diploma.Id, "Reason")));

        Assert.Contains("not pending", error.Message);
        Assert.Equal(SupervisorAssignmentStatus.Confirmed, diploma.SupervisorAssignmentStatus);
    }
    private sealed class RecordingTransaction(List<string> effects, bool fail = false) : IApplicationDbTransaction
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
