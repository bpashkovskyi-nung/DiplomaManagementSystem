using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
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
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryAdmissionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task AdmitAsync_MissingRequiredDocuments_DoesNotSaveOrPublish(bool feedback, bool review)
    {
        await using Scenario scenario = await Scenario.CreateAsync(feedback, review);
        SecretaryDiplomaActionService service = scenario.CreateService();

        await Assert.ThrowsAsync<DomainException>(() =>
            service.AdmitAsync(scenario.ActorId, scenario.SessionId, new AdmitDiplomaDto(scenario.Diploma.Id)));

        Assert.Equal(DiplomaLifecycleStatus.ReadyForAdmission, scenario.Diploma.LifecycleStatus);
        Assert.Empty(scenario.Audits);
        Assert.Empty(scenario.Notifications);
        Assert.False(scenario.Db.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task AdmitAsync_BothDocuments_UpdatesAdmissionAndPublishesAfterSave()
    {
        await using Scenario scenario = await Scenario.CreateAsync(true, true);
        SecretaryDiplomaActionService service = scenario.CreateService();

        await service.AdmitAsync(scenario.ActorId, scenario.SessionId, new AdmitDiplomaDto(scenario.Diploma.Id));

        Assert.Equal(DiplomaLifecycleStatus.Admitted, scenario.Diploma.LifecycleStatus);
        Assert.Equal(DiplomaLifecycleStatus.Admitted, scenario.Diploma.LifecycleStatus);
        AuditLogEntry audit = Assert.Single(scenario.Audits);
        Assert.Equal(scenario.ActorId, audit.PerformedById);
        Assert.Equal(scenario.Diploma.Id, audit.EntityId);
        Assert.Equal("Admit", audit.Action);
        Assert.Equal(DiplomaLifecycleStatus.ReadyForAdmission.ToString(), audit.OldValue);
        Assert.Equal(DiplomaLifecycleStatus.Admitted.ToString(), audit.NewValue);
        Assert.Equal(scenario.SessionId, audit.DefenceSessionId);
        DiplomaStatusNotification notification = Assert.Single(scenario.Notifications);
        Assert.Equal(DiplomaStatusNotificationKind.DiplomaAdmitted, notification.Kind);
        Assert.Equal(scenario.Diploma.Id, notification.DiplomaId);
        Assert.Equal(scenario.Diploma.StudentId, notification.StudentId);
        Assert.Equal(scenario.Diploma.SupervisorId, notification.SupervisorId);
    }

    private sealed class Scenario : IAsyncDisposable
    {
        public Guid ActorId { get; } = Guid.NewGuid();
        public Guid SessionId { get; } = Guid.NewGuid();
        public ApplicationDbContext Db { get; }
        public Diploma Diploma { get; }
        public List<AuditLogEntry> Audits { get; } = [];
        public List<DiplomaStatusNotification> Notifications { get; } = [];

        private Scenario()
        {
            Db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options);
            Diploma = new Diploma
            {
                Id = Guid.NewGuid(),
                DefenceSessionId = SessionId,
                DefenceSession = new DefenceSession { Id = SessionId },
                StudentId = Guid.NewGuid(),
                SupervisorId = Guid.NewGuid(),
                LifecycleStatus = DiplomaLifecycleStatus.ReadyForAdmission,
            };
        }

        public static async Task<Scenario> CreateAsync(bool feedback, bool review)
        {
            Scenario scenario = new();
            scenario.Db.Diplomas.Add(scenario.Diploma);
            if (feedback)
            {
                scenario.Db.DiplomaDocuments.Add(new DiplomaDocument
                {
                    Id = Guid.NewGuid(),
                    DiplomaId = scenario.Diploma.Id,
                    Kind = DiplomaDocumentKind.SupervisorFeedback,
                });
            }

            if (review)
            {
                scenario.Db.DiplomaDocuments.Add(new DiplomaDocument
                {
                    Id = Guid.NewGuid(),
                    DiplomaId = scenario.Diploma.Id,
                    Kind = DiplomaDocumentKind.ExternalReview,
                });
            }

            await scenario.Db.SaveChangesAsync();
            return scenario;
        }

        public SecretaryDiplomaActionService CreateService()
        {
            IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, args) =>
            {
                DiplomaWritableCriteria criteria = Assert.IsType<DiplomaWritableCriteria>(args[0]);
                Assert.Equal(SessionId, criteria.SessionId);
                Assert.Equal(Diploma.Id, criteria.DiplomaId);
                return Task.FromResult<Diploma?>(Diploma);
            });
            IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
            IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
            {
                Assert.Equal(DiplomaAction.AdmitDiploma, args[2]);
                return Task.CompletedTask;
            });
            IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
            {
                Audits.Add(Assert.IsType<AuditLogEntry>(args[0]));
                return Task.CompletedTask;
            });
            ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) =>
                Task.FromResult<DiplomaTopicVersion?>(null));
            IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
                Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
            IDiplomaStatusNotificationPublisher publisher = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
            {
                Assert.False(Db.ChangeTracker.HasChanges());
                Notifications.Add(Assert.IsType<DiplomaStatusNotification>(args[0]));
                return Task.CompletedTask;
            });

            return new SecretaryDiplomaActionService(Db, guard, audit, auth, queries, null!, topics, steps,
                null!, null!, new DiplomaAdmissionService(), null!, null!,
                new DiplomaLifecycleService(new AdmissionReadinessService()), publisher);
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }
}
