using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class SessionReadScopeTests
{
    [Fact]
    public async Task ReadSessionAndAuthorization_IncludeOnlyRequestedDiploma()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid session = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            DefenceSessionId = session,
            DefenceSession = new DefenceSession { Id = session, Status = DefenceSessionStatus.Active },
        };
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        DiplomaQueries queries = new(db);

        Assert.Equal(diploma.Id, (await queries.FindForAuthorizationAsync(diploma.Id))?.Id);
        Assert.Null(await queries.FindDetailsReadAsync(Guid.NewGuid(), diploma.Id));
        Assert.Equal(diploma.Id, Assert.Single(await queries.ListForSessionReadAsync(session)).Id);
        Assert.Empty(await queries.ListForSessionReadAsync(Guid.NewGuid()));
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
