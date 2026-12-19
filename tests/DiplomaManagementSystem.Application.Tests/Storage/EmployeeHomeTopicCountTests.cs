using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Storage;

public sealed class EmployeeHomeTopicCountTests
{
    [Fact]
    public async Task CountPendingTopics_ScopesSupervisorSessionAndStatus()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid supervisor = Guid.NewGuid();
        DefenceSession active = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Active };
        DefenceSession archived = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Archived };
        Diploma current = new() { Id = Guid.NewGuid(), SupervisorId = supervisor, DefenceSession = active };
        Diploma other = new() { Id = Guid.NewGuid(), SupervisorId = Guid.NewGuid(), DefenceSession = active };
        Diploma old = new() { Id = Guid.NewGuid(), SupervisorId = supervisor, DefenceSession = archived };
        db.DiplomaTopicVersions.AddRange(
            new DiplomaTopicVersion { Id = Guid.NewGuid(), Diploma = current, Status = TopicVersionStatus.PendingSupervisor },
            new DiplomaTopicVersion { Id = Guid.NewGuid(), Diploma = current, Status = TopicVersionStatus.PendingHead },
            new DiplomaTopicVersion { Id = Guid.NewGuid(), Diploma = other, Status = TopicVersionStatus.PendingSupervisor },
            new DiplomaTopicVersion { Id = Guid.NewGuid(), Diploma = old, Status = TopicVersionStatus.PendingSupervisor });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ChangeTracker.Clear();
        EmployeeHomeQueries queries = new(db);

        Assert.Equal(1, await queries.CountPendingSupervisorTopicsAsync(supervisor, TestContext.Current.CancellationToken));
        Assert.Equal(0, await queries.CountPendingSupervisorTopicsAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
        Assert.Equal(1, await queries.CountPendingHeadTopicsAsync([active.Id], TestContext.Current.CancellationToken));
        Assert.Equal(0, await queries.CountPendingHeadTopicsAsync([archived.Id], TestContext.Current.CancellationToken));
        Assert.Equal(0, await queries.CountPendingHeadTopicsAsync([], TestContext.Current.CancellationToken));
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
