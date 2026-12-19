using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class DashboardQueryStateTests
{
    [Fact]
    public async Task Dashboard_UsesLatestTopicAndIncludesMissingTopic()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid session = Guid.NewGuid();
        Diploma first = new() { Id = Guid.NewGuid(), DefenceSessionId = session, StudentId = Guid.NewGuid() };
        Diploma second = new() { Id = Guid.NewGuid(), DefenceSessionId = session, StudentId = Guid.NewGuid() };
        db.Diplomas.AddRange(first, second);
        db.DiplomaTopicVersions.AddRange(
            new DiplomaTopicVersion { Id = Guid.NewGuid(), DiplomaId = first.Id, VersionNumber = 1, Status = TopicVersionStatus.Rejected },
            new DiplomaTopicVersion { Id = Guid.NewGuid(), DiplomaId = first.Id, VersionNumber = 2, Status = TopicVersionStatus.PendingHead });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var states = await new DiplomaQueries(db).ListDashboardStatesForSessionAsync(session);

        Assert.Equal(2, states.Count);
        Assert.Contains(states, state => state.LatestTopicStatus == TopicVersionStatus.PendingHead);
        Assert.Contains(states, state => state.LatestTopicStatus is null);
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
