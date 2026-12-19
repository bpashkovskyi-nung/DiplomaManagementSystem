using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class StudentReadinessSuccessCoverageTests
{
    [Fact]
    public async Task DeclareWorkReadyAsync_ApprovedTopicAndFile_StartsReview()
    {
        Guid student = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            SupervisorId = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            ReviewerId = Guid.NewGuid(),
            ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned,
            LifecycleStatus = DiplomaLifecycleStatus.WorkInProgressByStudent,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active }
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) =>
            Task.FromResult<DiplomaTopicVersion?>(new() { Status = TopicVersionStatus.Approved }));
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
            Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        IDiplomaDocumentService documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((_, _) => Task.FromResult(true));
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) => { effects.Add("audit"); return Task.CompletedTask; });
        IDiplomaStatusNotificationPublisher notify = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, _) => { effects.Add("notify"); return Task.CompletedTask; });
        StudentDiplomaService service = new(db, queries, null!, topics, steps, null!, null!, guard,
            null!, null!, new DiplomaLifecycleService(new AdmissionReadinessService()), new WorkReadinessService(),
            new AdmissionWorkflowService(), documents, null!, audit, notify);
        await service.DeclareWorkReadyAsync(student, diploma.Id);
        Assert.Equal(AdmissionStep.SupervisorFeedback, diploma.CurrentAdmissionStep);
        Assert.False(diploma.AwaitingAdmissionCorrection);
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }
}
