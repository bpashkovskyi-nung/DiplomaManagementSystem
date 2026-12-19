using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SupervisorOverrideSuccessTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OverrideSupervisorAsync_ActiveEmployee_RecordsChangeAndNotifies(bool sameSupervisor)
    {
        Guid session = Guid.NewGuid();
        Guid old = Guid.NewGuid();
        Guid next = sameSupervisor ? old : Guid.NewGuid();
        Guid actor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            DefenceSessionId = session,
            SupervisorId = old,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            DefenceSession = new DefenceSession { Id = session, DepartmentId = Guid.NewGuid(), Status = DefenceSessionStatus.Active },
        };
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.OverrideSupervisor, args[2]);
            Assert.Equal(session, args[3]);
            effects.Add("authorize");
            return Task.CompletedTask;
        });
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, args) =>
        {
            Assert.Equal(next, args[0]);
            Assert.Equal(diploma.DefenceSession.DepartmentId, args[1]);
            return Task.FromResult(true);
        });
        var workload = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((_, _) =>
        {
            effects.Add("capacity");
            return Task.CompletedTask;
        });
        var topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        var steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) => Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        var audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            AuditLogEntry entry = Assert.IsType<AuditLogEntry>(args[0]);
            Assert.Equal("OverrideSupervisor", entry.Action);
            Assert.Equal(old.ToString(), entry.OldValue);
            Assert.Equal(next.ToString(), entry.NewValue);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        var notifications = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            DiplomaStatusNotification notice = Assert.IsType<DiplomaStatusNotification>(args[0]);
            Assert.Equal(DiplomaStatusNotificationKind.SupervisorOverridden, notice.Kind);
            Assert.Equal(old, notice.PreviousSupervisorId);
            Assert.Equal(next, notice.SupervisorId);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        SecretaryDiplomaActionService service = new(db, guard, audit, auth, queries, users, topics, steps, workload, null!, null!,
            new SecretarySupervisorOverrideService(), null!,
            new DiplomaLifecycleService(new AdmissionReadinessService()), notifications);

        await service.OverrideSupervisorAsync(actor, session, new OverrideSupervisorDto(diploma.Id, next, "  reason  "));

        Assert.Equal(next, diploma.SupervisorId);
        Assert.Equal(SupervisorAssignmentStatus.Confirmed, diploma.SupervisorAssignmentStatus);
        Assert.Equal(actor, Assert.Single(db.DiplomaComments).AuthorId);
        Assert.Equal(sameSupervisor ? new[] { "authorize", "audit", "save", "notify" }
            : new[] { "authorize", "capacity", "audit", "save", "notify" }, effects);
    }
}
