using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class StudentDiplomaTransitionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubmitTopicAsync_RequiresConfirmedSupervisorBeforeWriting(bool confirmed)
    {
        Guid student = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSessionId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
            SupervisorId = Guid.NewGuid(),
            SupervisorAssignmentStatus = confirmed ? SupervisorAssignmentStatus.Confirmed : SupervisorAssignmentStatus.Pending,
        };
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using ApplicationDbContext db = new(options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindWritableAsync), method.Name);
            DiplomaWritableCriteria criteria = Assert.IsType<DiplomaWritableCriteria>(args[0]);
            Assert.Equal(student, criteria.StudentId);
            Assert.Equal(diploma.Id, criteria.DiplomaId);
            return Task.FromResult<Diploma?>(diploma);
        });
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, args) =>
        {
            Assert.Same(diploma.DefenceSession, args[0]);
            return null;
        });
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((method, _) =>
        {
            Assert.Equal(nameof(ITopicVersionQueries.ListForDiplomaWritableAsync), method.Name);
            return Task.FromResult(new List<DiplomaTopicVersion>());
        });
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((method, _) =>
        {
            Assert.Equal(nameof(IAdmissionStepQueries.ListForDiplomaAsync), method.Name);
            return Task.FromResult(new List<DiplomaAdmissionStepAttempt>());
        });
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((method, args) =>
        {
            Assert.Equal(nameof(IAuditLogWriter.WriteAsync), method.Name);
            Assert.Equal("SubmitTopic", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        IDiplomaStatusNotificationPublisher notifications = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaStatusNotificationPublisher.PublishAsync), method.Name);
            DiplomaStatusNotification notification = Assert.IsType<DiplomaStatusNotification>(args[0]);
            Assert.Equal(DiplomaStatusNotificationKind.TopicSubmitted, notification.Kind);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        StudentDiplomaService service = new(db, queries, null!, topics, steps, null!, null!, guard,
            null!, new DiplomaTopicService(), new DiplomaLifecycleService(new AdmissionReadinessService()),
            null!, null!, null!, null!, audit, notifications);

        Task operation = service.SubmitTopicAsync(student, new SubmitTopicDto(diploma.Id, "Тема"));
        if (!confirmed)
        {
            await Assert.ThrowsAsync<DomainException>(() => operation);
            Assert.Empty(effects);
            Assert.Empty(db.ChangeTracker.Entries<DiplomaTopicVersion>());
            return;
        }

        await operation;
        DiplomaTopicVersion version = Assert.Single(db.DiplomaTopicVersions);
        Assert.Equal(diploma.Id, version.DiplomaId);
        Assert.Equal("Тема", version.Title);
        Assert.Equal(1, version.VersionNumber);
        Assert.Equal(TopicVersionStatus.PendingSupervisor, version.Status);
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }

    [Fact]
    public async Task SubmitTopicAsync_OtherStudentsDiploma_RejectsBeforeWriting()
    {
        Guid student = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindWritableAsync), method.Name);
            DiplomaWritableCriteria criteria = Assert.IsType<DiplomaWritableCriteria>(args[0]);
            Assert.Equal(student, criteria.StudentId);
            Assert.Equal(diploma, criteria.DiplomaId);
            return Task.FromResult<Diploma?>(null);
        });
        StudentDiplomaService service = new(null!, queries, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!, null!, null!);
        await Assert.ThrowsAsync<DomainException>(() => service.SubmitTopicAsync(student, new SubmitTopicDto(diploma, "Тема")));
    }
}
