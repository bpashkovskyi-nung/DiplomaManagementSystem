using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class DiplomaQueryScopeTests
{
    [Fact]
    public async Task PendingQueues_RespectOwnerSessionAndCorrection()
    {
        Guid supervisor = Guid.NewGuid();
        using ApplicationDbContext db = CreateContext();
        Diploma active = CreateDiploma(supervisor, DefenceSessionStatus.Active);
        Diploma archived = CreateDiploma(supervisor, DefenceSessionStatus.Archived);
        Diploma other = CreateDiploma(Guid.NewGuid(), DefenceSessionStatus.Active);
        Diploma correction = CreateDiploma(supervisor, DefenceSessionStatus.Active);
        correction.LifecycleStatus = AdmissionStatusMapping.ToStatus(correction.CurrentAdmissionStep!.Value, true);
        db.Diplomas.AddRange(active, archived, other, correction);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        IDiplomaQueries queries = new DiplomaQueries(db);
        IEmployeeHomeQueries home = new EmployeeHomeQueries(db);

        List<Diploma> queue = await queries.ListPendingCheckpointsByStepAsync(
            AdmissionStep.SupervisorFeedback, query => query.Where(d => d.SupervisorId == supervisor));

        Assert.Equal(active.Id, Assert.Single(queue).Id);
        Assert.Equal(2, await home.CountPendingSupervisorStudentsAsync(supervisor));
        Assert.Equal(2, await home.CountPendingSupervisorFeedbackAsync(supervisor));
        Assert.True(await home.HasAnySupervisorDiplomasAsync(supervisor, active.DefenceSession.DepartmentId));
        Assert.False(await home.HasAnySupervisorDiplomasAsync(supervisor, Guid.NewGuid()));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task FindWritableAsync_RestrictsAllCriteriaAndLoadsRequestedRelations()
    {
        using ApplicationDbContext db = CreateContext();
        Diploma diploma = CreateDiploma(Guid.NewGuid(), DefenceSessionStatus.Active);
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        IDiplomaQueries queries = new DiplomaQueries(db);

        Assert.Null(await queries.FindWritableAsync(new DiplomaWritableCriteria(diploma.Id, StudentId: Guid.NewGuid())));
        Assert.Null(await queries.FindWritableAsync(new DiplomaWritableCriteria(diploma.Id, SupervisorId: Guid.NewGuid())));
        Assert.Null(await queries.FindWritableAsync(new DiplomaWritableCriteria(diploma.Id, SessionId: Guid.NewGuid())));
        Diploma? found = await queries.FindWritableAsync(new DiplomaWritableCriteria(
            diploma.Id, diploma.StudentId, diploma.SupervisorId, diploma.DefenceSessionId, true, true));

        Assert.NotNull(found);
        Assert.True(db.Entry(found).Collection(d => d.AdmissionStepAttempts).IsLoaded);
        Assert.True(db.Entry(found).Collection(d => d.TopicVersions).IsLoaded);
        Assert.True(db.Entry(found).Reference(d => d.DefenceSession).IsLoaded);
    }

    private static ApplicationDbContext CreateContext() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static Diploma CreateDiploma(Guid supervisor, DefenceSessionStatus status)
    {
        Guid session = Guid.NewGuid();
        return new Diploma
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.SupervisorFeedback),
            DefenceSessionId = session,
            DefenceSession = new DefenceSession { Id = session, DepartmentId = Guid.NewGuid(), Status = status },
        };
    }
}
