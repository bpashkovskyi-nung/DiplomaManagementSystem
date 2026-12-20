using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class AdmissionFeedbackSuccessTests
{
    [Fact]
    public async Task CompleteSupervisorFeedbackAsync_WithDocument_RecordsAndPublishes()
    {
        Guid actor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = actor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            DefenceSessionId = Guid.NewGuid(),
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.SupervisorFeedback),
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        diploma.DefenceSession.Id = diploma.DefenceSessionId;
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        List<string> effects = [];
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.CompleteSupervisorCheckpoint, args[2]);
            effects.Add("authorize");
            return Task.CompletedTask;
        });
        var topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        var steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) => Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        var documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((_, args) =>
        {
            Assert.Equal(actor, args[0]);
            Assert.Equal(AdmissionStep.SupervisorFeedback, args[2]);
            Assert.Equal(Assert.Single(diploma.AdmissionStepAttempts).Id, args[3]);
            effects.Add("upload");
            return Task.FromResult(new DiplomaDocumentDto(Guid.NewGuid(), DiplomaDocumentKind.SupervisorFeedback,
                1, "feedback.pdf", "/file", 1, DateTimeOffset.UtcNow, null));
        });
        var audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            Assert.Equal("CompleteAdmissionStep", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        var notifications = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            DiplomaStatusNotification notice = Assert.IsType<DiplomaStatusNotification>(args[0]);
            Assert.Equal(AdmissionStep.SupervisorFeedback, notice.AdmissionStep);
            Assert.True(notice.CheckpointPassed);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        AdmissionReviewService service = new(db, guard, auth, queries, null!, null!, topics, steps,
            new AdmissionWorkflowService(), new DiplomaLifecycleService(new AdmissionReadinessService()),
            documents, audit, notifications);
        using MemoryStream stream = new([1]);

        await service.CompleteSupervisorFeedbackAsync(actor,
            new CompleteCheckpointDto(diploma.Id, CheckpointOutcome.Approved, null),
            new UploadFileContent(stream, "feedback.pdf", "application/pdf", 1));

        Assert.Equal(AdmissionStep.FormattingReview, diploma.CurrentAdmissionStep);
        Assert.Equal(actor, Assert.Single(diploma.AdmissionStepAttempts).RecordedById);
        Assert.Equal(new[] { "authorize", "upload", "audit", "notify" }, effects);
    }
}
