using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class LatestStudentDiplomaScopeTests
{
    [Fact]
    public async Task FindLatestForStudentRead_OrdersByCreationAndExcludesOtherStudents()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid student = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Diploma older = new() { Id = Guid.NewGuid(), StudentId = student, DefenceSessionId = session, CreatedAt = DateTimeOffset.UnixEpoch };
        Diploma latest = new() { Id = Guid.NewGuid(), StudentId = student, DefenceSessionId = session, CreatedAt = DateTimeOffset.UnixEpoch.AddDays(1) };
        Diploma other = new() { Id = Guid.NewGuid(), StudentId = Guid.NewGuid(), DefenceSessionId = session, CreatedAt = DateTimeOffset.UnixEpoch.AddDays(2) };
        db.DefenceSessions.Add(new DefenceSession { Id = session });
        db.Diplomas.AddRange(older, latest, other);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Diploma? result = await new DiplomaQueries(db).FindLatestForStudentReadAsync(student);

        Assert.Equal(latest.Id, result?.Id);
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
