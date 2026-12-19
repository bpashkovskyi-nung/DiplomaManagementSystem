using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class SupervisorProgressWriteTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetActualPercentAsync_NewOrExisting_RecordsAndAudits(bool existing)
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid diplomaId = Guid.NewGuid();
        Guid milestone = Guid.NewGuid();
        db.Diplomas.Add(new Diploma
        {
            Id = diplomaId,
            DefenceSessionId = session,
            DefenceSession = new DefenceSession { Id = session, Status = DefenceSessionStatus.Active }
        });
        db.DefenceSessionMilestones.Add(new DefenceSessionMilestone { Id = milestone, DefenceSessionId = session });
        Guid progressId = Guid.NewGuid();
        if (existing)
        {
            db.DiplomaMilestoneProgressEntries.Add(new DiplomaMilestoneProgress
            {
                Id = progressId,
                DiplomaId = diplomaId,
                MilestoneId = milestone,
                ActualPercent = 25
            });
        }

        await db.SaveChangesAsync();
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(actor, args[0]);
            Assert.Equal(DiplomaAction.RecordMilestoneProgress, args[2]);
            effects.Add("authorize");
            return Task.CompletedTask;
        });
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        var audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            AuditLogEntry entry = Assert.IsType<AuditLogEntry>(args[0]);
            Assert.Equal(existing ? "25" : null, entry.OldValue);
            Assert.Equal("70", entry.NewValue);
            if (existing)
            {
                Assert.Equal(progressId, entry.EntityId);
            }

            effects.Add("audit");
            return Task.CompletedTask;
        });
        SupervisorProgressService service = new(db, guard, auth, null!, new DefenceSessionMilestoneService(), audit);

        await service.SetActualPercentAsync(actor, new SetMilestoneProgressDto(diplomaId, milestone, 70));

        var progress = Assert.Single(db.DiplomaMilestoneProgressEntries);
        Assert.Equal(70, progress.ActualPercent);
        Assert.Equal(actor, progress.RecordedByUserId);
        Assert.Equal(new[] { "authorize", "audit", "save" }, effects);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task SetActualPercentAsync_OutOfRange_RejectsBeforeAuthorization(int percent)
    {
        SupervisorProgressService service = new(null!, null!, null!, null!, new DefenceSessionMilestoneService(), null!);
        await Assert.ThrowsAsync<DomainException>(() =>
            service.SetActualPercentAsync(Guid.NewGuid(), new SetMilestoneProgressDto(Guid.NewGuid(), Guid.NewGuid(), percent)));
    }
}

public sealed class DefenceDateRequestFlowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestAsStudentAsync_Admitted_SavesOnceAndPublishes(bool repeat)
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid student = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid diplomaId = Guid.NewGuid();
        Guid option = Guid.NewGuid();
        db.Diplomas.Add(new Diploma
        {
            Id = diplomaId,
            StudentId = student,
            DefenceSessionId = session,
            AdmissionStatus = DiplomaAdmissionStatus.Admitted,
            DefenceSession = new DefenceSession { Id = session, Status = DefenceSessionStatus.Active }
        });
        db.DefenceDateOptions.Add(new DefenceDateOption { Id = option, DefenceSessionId = session, Date = new DateOnly(2026, 6, 15) });
        await db.SaveChangesAsync();
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        var audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            Assert.Equal("RequestDefenceDate", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        var notify = WorkflowBoundaryTests.Stub.Make<IDiplomaStatusNotificationPublisher>((_, args) =>
        {
            Assert.Equal(DiplomaStatusNotificationKind.DefenceDateRequested, Assert.IsType<DiplomaStatusNotification>(args[0]).Kind);
            effects.Add("notify");
            return Task.CompletedTask;
        });
        DefenceDateRequestService service = new(db, guard, null!, null!, new DefenceDatePreferenceService(), audit, notify);
        RequestDefenceDateDto request = new(diplomaId, option);
        await service.RequestAsStudentAsync(student, request);
        if (repeat)
        {
            await Assert.ThrowsAsync<DomainException>(() => service.RequestAsStudentAsync(student, request));
        }

        Assert.Equal(DefenceDateRequesterType.Student, Assert.Single(db.DefenceDatePreferences).RequesterType);
        Assert.Equal(new[] { "audit", "save", "notify" }, effects);
    }

    [Fact]
    public async Task GetFormForSupervisorAsync_OnlyConfirmedOwner_OrdersSessionDates()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        db.Diplomas.Add(new Diploma
        {
            Id = diploma,
            StudentId = student,
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            AdmissionStatus = DiplomaAdmissionStatus.Admitted,
            DefenceSessionId = session,
            DefenceSession = new DefenceSession { Id = session, Status = DefenceSessionStatus.Active }
        });
        db.DefenceDateOptions.AddRange(
            new DefenceDateOption { Id = Guid.NewGuid(), DefenceSessionId = session, Date = new DateOnly(2026, 7, 2) },
            new DefenceDateOption { Id = Guid.NewGuid(), DefenceSessionId = session, Date = new DateOnly(2026, 7, 1) },
            new DefenceDateOption { Id = Guid.NewGuid(), DefenceSessionId = Guid.NewGuid(), Date = new DateOnly(2026, 6, 1) });
        await db.SaveChangesAsync();
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, _) =>
            Task.FromResult(new Dictionary<Guid, ApplicationUser> { [student] = new() { FullName = "Student" } }));
        DefenceDateRequestService service = new(db, null!, null!, users, null!, null!, null!);

        Assert.Null(await service.GetFormForSupervisorAsync(Guid.NewGuid(), diploma));
        var form = Assert.IsType<DefenceDateRequestFormDto>(await service.GetFormForSupervisorAsync(supervisor, diploma));
        Assert.True(form.CanRequest);
        Assert.Equal("Student", form.StudentFullName);
        Assert.Equal(new[] { new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 2) }, form.AvailableDates.Select(d => d.Date));
        Assert.True(Assert.IsType<DefenceDateRequestFormDto>(await service.GetFormForStudentAsync(student)).CanRequest);
    }
}
