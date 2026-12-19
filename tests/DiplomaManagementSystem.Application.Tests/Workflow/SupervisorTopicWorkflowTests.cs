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
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class SupervisorTopicWorkflowTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReviewTopicAsync_PendingSupervisor_RecordsDecisionAndNotifies(bool approve)
    {
        await using Fixture fixture = await Fixture.CreateAsync();
        using CancellationTokenSource cancellation = new();
        if (approve)
        {
            await fixture.Service.ApproveTopicAsync(fixture.Supervisor,
                new ApproveTopicDto(fixture.Version.Id, "  approved  "), cancellation.Token);
        }
        else
        {
            await fixture.Service.RejectTopicAsync(fixture.Supervisor,
                new ReviewTopicDto(fixture.Version.Id, "  revise  "), cancellation.Token);
        }

        Assert.Equal(approve ? TopicVersionStatus.PendingHead : TopicVersionStatus.Rejected, fixture.Version.Status);
        Assert.Equal(fixture.Supervisor, approve ? fixture.Version.SupervisorReviewedById : fixture.Version.ReviewedById);
        Assert.Equal(approve ? null : "revise", fixture.Version.RejectionReason);
        Assert.Equal(approve ? "ApproveTopicAsSupervisor" : "RejectTopicAsSupervisor", Assert.Single(fixture.Audits).Action);
        DiplomaStatusNotification notice = Assert.Single(fixture.Notifications);
        Assert.Equal(approve ? DiplomaStatusNotificationKind.TopicApprovedBySupervisor : DiplomaStatusNotificationKind.TopicRejectedBySupervisor, notice.Kind);
        Assert.Equal(fixture.Diploma.Id, notice.DiplomaId);
        Assert.Equal(fixture.Version.Title, notice.TopicTitle);
        Assert.Equal(approve ? null : "  revise  ", notice.Detail);
        Assert.Equal(approve ? "approved" : null,
            (await fixture.Db.DiplomaComments.SingleOrDefaultAsync())?.Body);
        Assert.Equal(1, fixture.SaveCount);
        Assert.Equal(cancellation.Token, fixture.LastToken);
    }

    [Fact]
    public async Task ApproveTopicAsync_WrongState_DoesNotSaveOrPublish()
    {
        await using Fixture fixture = await Fixture.CreateAsync();
        fixture.Version.Status = TopicVersionStatus.PendingHead;

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            fixture.Service.ApproveTopicAsync(fixture.Supervisor, new ApproveTopicDto(fixture.Version.Id, null)));

        Assert.Equal(AuthorizationMessages.TopicVersionWrongState, error.Message);
        Assert.Empty(fixture.Audits);
        Assert.Empty(fixture.Notifications);
        Assert.Equal(0, fixture.SaveCount);
    }

    [Fact]
    public async Task RejectTopicAsync_MissingReason_DoesNotChangeVersion()
    {
        await using Fixture fixture = await Fixture.CreateAsync();
        await Assert.ThrowsAsync<DomainException>(() =>
            fixture.Service.RejectTopicAsync(fixture.Supervisor, new ReviewTopicDto(fixture.Version.Id, " ")));

        Assert.Equal(TopicVersionStatus.PendingSupervisor, fixture.Version.Status);
        Assert.Empty(fixture.Audits);
        Assert.Empty(fixture.Notifications);
        Assert.Equal(0, fixture.SaveCount);
    }

    [Fact]
    public async Task SubmitTopicForStudentAsync_ConfirmedSupervisor_SupersedesAndCreatesHeadReview()
    {
        await using Fixture fixture = await Fixture.CreateAsync();

        await fixture.Service.SubmitTopicForStudentAsync(fixture.Supervisor,
            new SubmitTopicForStudentDto(fixture.Diploma.Id, "  New title  "));

        Assert.Equal(TopicVersionStatus.Superseded, fixture.Version.Status);
        DiplomaTopicVersion next = Assert.Single(await fixture.Db.DiplomaTopicVersions.Where(x => x.VersionNumber == 2).ToListAsync());
        Assert.Equal("New title", next.Title);
        Assert.Equal(TopicVersionStatus.PendingHead, next.Status);
        Assert.Equal(fixture.Supervisor, next.SupervisorReviewedById);
        Assert.Equal("SubmitTopicAsSupervisor", Assert.Single(fixture.Audits).Action);
        Assert.Equal("New title", Assert.Single(fixture.Notifications).TopicTitle);
        Assert.Equal(1, fixture.SaveCount);
    }

    [Fact]
    public async Task SubmitTopicForStudentAsync_UnconfirmedSupervisor_RejectsWithoutChanges()
    {
        await using Fixture fixture = await Fixture.CreateAsync();
        fixture.Diploma.SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending;

        await Assert.ThrowsAsync<DomainException>(() => fixture.Service.SubmitTopicForStudentAsync(
            fixture.Supervisor, new SubmitTopicForStudentDto(fixture.Diploma.Id, "Title")));

        Assert.Equal(TopicVersionStatus.PendingSupervisor, fixture.Version.Status);
        Assert.Empty(fixture.Audits);
        Assert.Empty(fixture.Notifications);
        Assert.Equal(0, fixture.SaveCount);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public Guid Supervisor { get; } = Guid.NewGuid();
        public Diploma Diploma { get; }
        public DiplomaTopicVersion Version { get; }
        public ApplicationDbContext Db { get; }
        public SupervisorWorkflowService Service { get; }
        public List<AuditLogEntry> Audits { get; } = [];
        public List<DiplomaStatusNotification> Notifications { get; } = [];
        public int SaveCount { get; private set; }
        public CancellationToken LastToken { get; private set; }

        private Fixture()
        {
            Db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            Diploma = new Diploma
            {
                Id = Guid.NewGuid(),
                StudentId = Guid.NewGuid(),
                DefenceSessionId = Guid.NewGuid(),
                SupervisorId = Supervisor,
                SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
                DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
            };
            Diploma.DefenceSession.Id = Diploma.DefenceSessionId;
            Version = new DiplomaTopicVersion
            {
                Id = Guid.NewGuid(),
                DiplomaId = Diploma.Id,
                Diploma = Diploma,
                VersionNumber = 1,
                Title = "Original",
                Status = TopicVersionStatus.PendingSupervisor,
            };
            IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(Diploma));
            ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((method, _) => method.Name switch
            {
                nameof(ITopicVersionQueries.FindWritableAsync) => Task.FromResult<DiplomaTopicVersion?>(Version),
                nameof(ITopicVersionQueries.GetLatestAsync) => Task.FromResult<DiplomaTopicVersion?>(Version),
                nameof(ITopicVersionQueries.ListForDiplomaWritableAsync) => Task.FromResult(new List<DiplomaTopicVersion> { Version }),
                _ => throw new InvalidOperationException(method.Name),
            });
            IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
                Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
            IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
            IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
            IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
            {
                Audits.Add(Assert.IsType<AuditLogEntry>(args[0]));
                return Task.CompletedTask;
            });
            IDiplomaStatusNotificationPublisher notifications = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
            {
                Notifications.Add(Assert.IsType<DiplomaStatusNotification>(args[0]));
                LastToken = (CancellationToken)args[1]!;
                return Task.CompletedTask;
            });
            Db.SavingChanges += (_, _) => SaveCount++;
            Service = new SupervisorWorkflowService(Db, queries, topics, steps, null!, guard, authorization,
                null!, new SupervisorConfirmationService(), new TopicReviewService(), new DiplomaTopicService(),
                new DiplomaLifecycleService(new AdmissionReadinessService()), audit, notifications);
        }

        public static async Task<Fixture> CreateAsync()
        {
            Fixture fixture = new();
            fixture.Db.Diplomas.Add(fixture.Diploma);
            fixture.Db.DiplomaTopicVersions.Add(fixture.Version);
            await fixture.Db.SaveChangesAsync();
            fixture.SaveCount = 0;
            return fixture;
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }
}
