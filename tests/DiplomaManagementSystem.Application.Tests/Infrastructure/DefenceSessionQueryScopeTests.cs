using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Infrastructure;

public sealed class DefenceSessionQueryScopeTests
{
    [Fact]
    public async Task FindForStudent_UsesAssignedSessionAndReturnsNullForUnassignedStudent()
    {
        using ApplicationDbContext db = new(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        DefenceSession session = new() { Id = Guid.NewGuid(), Year = 2026, Type = DefenceSessionType.Master, Semester = 1 };
        ApplicationUser assigned = new() { Id = Guid.NewGuid(), DefenceSessionId = session.Id };
        ApplicationUser unassigned = new() { Id = Guid.NewGuid() };
        db.DefenceSessions.Add(session);
        db.Users.AddRange(assigned, unassigned);
        await db.SaveChangesAsync();
        DefenceSessionQueries queries = new(db);

        Assert.True(await queries.ExistsAsync(session.Id));
        Assert.False(await queries.ExistsAsync(Guid.NewGuid()));
        Assert.Equal(DefenceSessionType.Master, await queries.GetTypeAsync(session.Id));
        Assert.Null(await queries.GetTypeAsync(Guid.NewGuid()));
        Assert.Equal(session.Id, (await queries.FindForStudentAsync(assigned.Id))?.Id);
        Assert.Null(await queries.FindForStudentAsync(unassigned.Id));
        Assert.Equal(2026, (await queries.FindSummaryAsync(session.Id))?.Year);
        Assert.Null(await queries.FindReadAsync(Guid.NewGuid()));
    }
}
