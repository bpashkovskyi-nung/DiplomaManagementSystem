using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class StudentResubmissionCoverageTests
{
    [Fact]
    public async Task SubmitTopicAsync_RejectedVersion_PreservesHistoryAndCreatesNextVersion()
    {
        Guid student = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            SupervisorId = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active }
        };
        DiplomaTopicVersion previous = new()
        {
            Id = Guid.NewGuid(),
            DiplomaId = diploma.Id,
            VersionNumber = 1,
            Status = TopicVersionStatus.Rejected,
            RejectionReason = "revise"
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) =>
            Task.FromResult(new List<DiplomaTopicVersion> { previous }));
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
            Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) => { effects.Add("audit"); return Task.CompletedTask; });
        IDiplomaStatusNotificationPublisher notify = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, _) => { effects.Add("notify"); return Task.CompletedTask; });
        StudentDiplomaService service = new(db, queries, null!, topics, steps, null!, null!, guard,
            null!, new DiplomaTopicService(), new DiplomaLifecycleService(new AdmissionReadinessService()),
            null!, null!, null!, null!, audit, notify);
        await service.SubmitTopicAsync(student, new SubmitTopicDto(diploma.Id, "Revised"));
        DiplomaTopicVersion next = Assert.Single(db.DiplomaTopicVersions);
        Assert.Equal(2, next.VersionNumber);
        Assert.Equal(TopicVersionStatus.PendingSupervisor, next.Status);
        Assert.Equal(TopicVersionStatus.Rejected, previous.Status);
        Assert.Equal("revise", previous.RejectionReason);
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }
}
