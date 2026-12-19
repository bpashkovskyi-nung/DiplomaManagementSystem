using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class SupervisorDecisionCoverageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RejectStudentAsync_Comment_PersistsBeforeNotification(bool includeComment)
    {
        Guid supervisor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            DefenceSessionId = Guid.NewGuid(),
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active }
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) => Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            Assert.Equal("RejectSupervisor", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        IDiplomaStatusNotificationPublisher notify = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            Assert.Equal(DiplomaStatusNotificationKind.SupervisorRejected, Assert.IsType<DiplomaStatusNotification>(args[0]).Kind);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        SupervisorWorkflowService service = new(db, queries, topics, steps, null!, guard, auth, null!,
            new SupervisorConfirmationService(), null!, null!, new DiplomaLifecycleService(new AdmissionReadinessService()), audit, notify);
        await service.RejectStudentAsync(supervisor, new SupervisorActionDto(diploma.Id, includeComment ? " revise " : null));
        Assert.Equal(SupervisorAssignmentStatus.Rejected, diploma.SupervisorAssignmentStatus);
        if (includeComment)
        {
            Assert.Equal("revise", Assert.Single(db.DiplomaComments).Body);
        }
        else
        {
            Assert.Empty(db.DiplomaComments);
        }
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }
}
