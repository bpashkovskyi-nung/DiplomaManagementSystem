using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class ReviewerReadScopeTests
{
    [Fact]
    public async Task ListForReviewerRead_ExcludesOtherAndArchivedWithoutTracking()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid reviewer = Guid.NewGuid();
        Diploma Create(Guid id, DefenceSessionStatus status)
        {
            Guid session = Guid.NewGuid();
            return new Diploma
            {
                Id = Guid.NewGuid(),
                StudentId = Guid.NewGuid(),
                ReviewerId = id,
                DefenceSessionId = session,
                DefenceSession = new DefenceSession { Id = session, Status = status },
            };
        }

        Diploma active = Create(reviewer, DefenceSessionStatus.Active);
        db.Diplomas.AddRange(active, Create(reviewer, DefenceSessionStatus.Archived),
            Create(Guid.NewGuid(), DefenceSessionStatus.Active));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(active.Id, Assert.Single(await new DiplomaQueries(db).ListForReviewerReadAsync(reviewer)).Id);
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
