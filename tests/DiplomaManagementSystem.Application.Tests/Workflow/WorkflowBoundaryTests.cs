using System.Reflection;

using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class WorkflowBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetMyDiplomaAsync_NoDiploma_ReturnsSessionContextWithoutAssignments(bool hasSession)
    {
        Guid studentId = Guid.NewGuid();
        DefenceSessionSummary? session = hasSession
            ? new(Guid.NewGuid(), 2026, DefenceSessionType.Master, 2)
            : null;
        IDiplomaQueries diplomas = Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindLatestForStudentReadAsync), method.Name);
            Assert.Equal(studentId, args[0]);
            return Task.FromResult<Diploma?>(null);
        });
        IDefenceSessionQueries sessions = Stub.Make<IDefenceSessionQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDefenceSessionQueries.FindForStudentAsync), method.Name);
            Assert.Equal(studentId, args[0]);
            return Task.FromResult(session);
        });
        StudentDiplomaService service = new(null!, diplomas, null!, null!, null!, null!, sessions,
            null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);

        var result = await service.GetMyDiplomaAsync(studentId);

        Assert.False(result.Header.HasDiploma);
        Assert.Null(result.Header.DiplomaId);
        Assert.Equal(session?.Type, result.Header.SessionType);
        Assert.Equal(hasSession, result.Header.SessionLabel is not null);
        Assert.Null(result.Assignments.SupervisorId);
        Assert.Empty(result.History.Checkpoints);
        Assert.Empty(result.SupervisorPool);
    }

    [Fact]
    public async Task ConfirmStudentAsync_AuthorizationDenied_DoesNotWrite()
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDiplomaAuthorizationService authorization = Deny(actor, diploma, DiplomaAction.ConfirmSupervisor);
        SupervisorWorkflowService service = new(TransactionContext(), null!, null!, null!, null!, null!, authorization,
            null!, null!, null!, null!, null!, null!, null!);

        await Assert.ThrowsAsync<DomainException>(() => service.ConfirmStudentAsync(actor, diploma));
    }

    [Fact]
    public async Task RejectStudentAsync_AuthorizationDenied_DoesNotWrite()
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDiplomaAuthorizationService authorization = Deny(actor, diploma, DiplomaAction.RejectSupervisor);
        SupervisorWorkflowService service = new(TransactionContext(), null!, null!, null!, null!, null!, authorization,
            null!, null!, null!, null!, null!, null!, null!);

        await Assert.ThrowsAsync<DomainException>(() =>
            service.RejectStudentAsync(actor, new SupervisorActionDto(diploma, "reason")));
    }

    [Fact]
    public async Task SelectSupervisorAsync_DiplomaNotOwnedByStudent_RejectsBeforeWriting()
    {
        Guid student = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDiplomaQueries queries = MissingWritableDiploma(criteria =>
        {
            Assert.Equal(diploma, criteria.DiplomaId);
            Assert.Equal(student, criteria.StudentId);
            Assert.Null(criteria.SessionId);
        });
        StudentDiplomaService service = new(null!, queries, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);

        await Assert.ThrowsAsync<DomainException>(() =>
            service.SelectSupervisorAsync(student, new SelectSupervisorDto(diploma, Guid.NewGuid())));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SelectSupervisorAsync_DepartmentMembershipControlsWriteAndNotification(bool active)
    {
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSessionId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { DepartmentId = department, Status = DefenceSessionStatus.Active },
        };
        List<string> effects = [];
        IDiplomaQueries queries = Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindWritableAsync), method.Name);
            Assert.Equal(student, Assert.IsType<DiplomaWritableCriteria>(args[0]).StudentId);
            return Task.FromResult<Diploma?>(diploma);
        });
        IUserDisplayQueries users = Stub.Make<IUserDisplayQueries>((method, args) =>
        {
            Assert.Equal(nameof(IUserDisplayQueries.IsActiveDepartmentEmployeeAsync), method.Name);
            Assert.Equal(supervisor, args[0]);
            Assert.Equal(department, args[1]);
            return Task.FromResult(active);
        });
        IApplicationDbContext db = Stub.Make<IApplicationDbContext>((method, _) =>
        {
            Assert.Equal(nameof(IApplicationDbContext.SaveChangesAsync), method.Name);
            effects.Add("save");
            return Task.FromResult(1);
        });
        IArchiveGuard guard = Stub.Make<IArchiveGuard>((_, args) =>
        {
            Assert.Same(diploma.DefenceSession, args[0]);
            return null;
        });
        IEmployeeWorkloadLimitService workload = Stub.Make<IEmployeeWorkloadLimitService>((method, args) =>
        {
            Assert.Equal(nameof(IEmployeeWorkloadLimitService.EnsureStudentCanRequestSupervisorAsync), method.Name);
            Assert.Equal(supervisor, args[0]);
            Assert.Equal(diploma.Id, args[1]);
            return Task.CompletedTask;
        });
        ITopicVersionQueries topics = Stub.Make<ITopicVersionQueries>((method, _) =>
        {
            Assert.Equal(nameof(ITopicVersionQueries.GetLatestAsync), method.Name);
            return Task.FromResult<DiplomaTopicVersion?>(null);
        });
        IAdmissionStepQueries steps = Stub.Make<IAdmissionStepQueries>((method, _) =>
        {
            Assert.Equal(nameof(IAdmissionStepQueries.ListForDiplomaAsync), method.Name);
            return Task.FromResult(new List<DiplomaAdmissionStepAttempt>());
        });
        IAuditLogWriter audit = Stub.Make<IAuditLogWriter>((method, args) =>
        {
            Assert.Equal(nameof(IAuditLogWriter.WriteAsync), method.Name);
            Assert.Equal("SelectSupervisor", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        IDiplomaStatusNotificationPublisher notifications = Stub.Make<IDiplomaStatusNotificationPublisher>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaStatusNotificationPublisher.PublishAsync), method.Name);
            Assert.Equal(DiplomaStatusNotificationKind.SupervisorSelected,
                Assert.IsType<DiplomaStatusNotification>(args[0]).Kind);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        StudentDiplomaService service = new(db, queries, users, topics, steps, null!, null!, guard,
            new SupervisorSelectionService(), null!, new DiplomaLifecycleService(new AdmissionReadinessService()),
            null!, null!, null!, workload, audit, notifications);
        Task operation = service.SelectSupervisorAsync(student, new SelectSupervisorDto(diploma.Id, supervisor));

        if (active)
        {
            await operation;
            Assert.Equal(supervisor, diploma.SupervisorId);
            Assert.Equal(SupervisorAssignmentStatus.Pending, diploma.SupervisorAssignmentStatus);
            Assert.Equal(new[] { "audit", "save", "notify" }, effects);
        }
        else
        {
            await Assert.ThrowsAsync<DomainException>(() => operation);
            Assert.Null(diploma.SupervisorId);
            Assert.Empty(effects);
        }
    }

    [Fact]
    public async Task AssignReviewerAsync_DiplomaOutsideSession_RejectsBeforeAuthorizationAndWrite()
    {
        Guid session = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDiplomaQueries queries = MissingWritableDiploma(criteria =>
        {
            Assert.Equal(diploma, criteria.DiplomaId);
            Assert.Equal(session, criteria.SessionId);
            Assert.True(criteria.IncludeAdmissionAttempts);
        });
        SecretaryDiplomaActionService service = new(TransactionContext(), null!, null!, null!, queries, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!);

        await Assert.ThrowsAsync<DomainException>(() =>
            service.AssignReviewerAsync(Guid.NewGuid(), session, new AssignReviewerDto(diploma, Guid.NewGuid())));
    }

    [Fact]
    public async Task CompleteAntiPlagiarismAsync_ApprovedWithoutDocument_RejectsBeforeWriting()
    {
        AdmissionReviewService service = new(null!, null!, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.CompleteAntiPlagiarismAsync(Guid.NewGuid(),
                new CompleteCheckpointDto(Guid.NewGuid(), CheckpointOutcome.Approved, null), null));
        Assert.Contains("файл", error.Message);
    }

    [Fact]
    public async Task GetAntiPlagiarismPendingAsync_NoAssignedSessions_ReturnsEmptyWithoutQueryingDiplomas()
    {
        IAnnualRoleQueries roles = Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(nameof(IAnnualRoleQueries.GetSessionIdsAsync), method.Name);
            Assert.Equal(AnnualRoleType.AntiPlagiarismOfficer, args[1]);
            return Task.FromResult(new List<Guid>());
        });
        AdmissionReviewService service = new(null!, null!, null!, null!, roles, null!, null!, null!,
            null!, null!, null!, null!, null!);

        Assert.Empty(await service.GetAntiPlagiarismPendingAsync(Guid.NewGuid()));
    }

    private static IDiplomaAuthorizationService Deny(Guid actor, Guid diploma, DiplomaAction action) =>
        Stub.Make<IDiplomaAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(diploma, args[1]);
            Assert.Equal(action, args[2]);
            throw new DomainException("Denied");
        });

    private static IDiplomaQueries MissingWritableDiploma(Action<DiplomaWritableCriteria> inspect) =>
        Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindWritableAsync), method.Name);
            inspect(Assert.IsType<DiplomaWritableCriteria>(args[0]));
            return Task.FromResult<Diploma?>(null);
        });

    private sealed class TestTransaction : IApplicationDbTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    public static IApplicationDbContext TransactionContext() =>
        Stub.Make<IApplicationDbContext>((method, _) => throw new InvalidOperationException(method.Name));

    public class Stub : DispatchProxy
    {
        private Func<MethodInfo, object?[], object?> handler = null!;
        private Func<IApplicationDbTransaction> transaction = () => new TestTransaction();

        public static T Make<T>(Func<MethodInfo, object?[], object?> handler, Func<IApplicationDbTransaction>? transaction = null) where T : class
        {
            T proxy = Create<T, Stub>();
            ((Stub)(object)proxy).handler = handler;
            if (transaction is not null)
            {
                ((Stub)(object)proxy).transaction = transaction;
            }
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod!.Name == nameof(IApplicationDbContext.BeginTransactionAsync)
                ? Task.FromResult(transaction())
                : handler(targetMethod, args ?? []);
    }
}
