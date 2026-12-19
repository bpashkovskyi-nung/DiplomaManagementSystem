using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class SupervisorReadScopeTests
{
    [Fact]
    public async Task FindForSupervisorReadAsync_RequiresConfirmedOwnerAndActiveSession()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid supervisor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            DefenceSessionId = session,
            DefenceSession = new DefenceSession { Id = session, Status = DefenceSessionStatus.Active },
        };
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        DiplomaQueries queries = new(db);

        Assert.Null(await queries.FindForSupervisorReadAsync(Guid.NewGuid(), diploma.Id));
        Assert.Equal(diploma.Id, (await queries.FindForSupervisorReadAsync(supervisor, diploma.Id))?.Id);
        Assert.Empty(db.ChangeTracker.Entries());
        diploma.DefenceSession.Status = DefenceSessionStatus.Archived;
        db.DefenceSessions.Update(diploma.DefenceSession);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Null(await queries.FindForSupervisorReadAsync(supervisor, diploma.Id));
    }
}
