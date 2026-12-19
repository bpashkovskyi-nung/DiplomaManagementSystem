using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee.Contracts;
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

public sealed class StudentSelectionCoverageTests
{
    [Fact]
    public async Task SelectSupervisorAsync_EligibleEmployee_SavesAndPublishes()
    {
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSessionId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, _) => Task.FromResult(true));
        IEmployeeWorkloadLimitService limits = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((_, _) => Task.CompletedTask);
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) => Task.FromResult<DiplomaTopicVersion?>(null));
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) => Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) => { effects.Add("audit"); return Task.CompletedTask; });
        IDiplomaStatusNotificationPublisher notify = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, _) => { effects.Add("notify"); return Task.CompletedTask; });
        StudentDiplomaService service = new(db, queries, users, topics, steps, null!, null!, guard,
            new SupervisorSelectionService(), null!, new DiplomaLifecycleService(new AdmissionReadinessService()),
            null!, null!, null!, limits, audit, notify);

        await service.SelectSupervisorAsync(student, new SelectSupervisorDto(diploma.Id, supervisor));
        Assert.Equal(supervisor, diploma.SupervisorId);
        Assert.Equal(SupervisorAssignmentStatus.Pending, diploma.SupervisorAssignmentStatus);
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }
}
