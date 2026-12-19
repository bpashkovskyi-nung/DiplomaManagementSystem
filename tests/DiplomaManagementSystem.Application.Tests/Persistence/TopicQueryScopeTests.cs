using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class TopicQueryScopeTests
{
    [Fact]
    public async Task ReviewQueues_ExcludeArchivedAndOtherSupervisors()
    {
        Guid supervisor = Guid.NewGuid();
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Diploma active = CreateDiploma(supervisor, DefenceSessionStatus.Active);
        Diploma archived = CreateDiploma(supervisor, DefenceSessionStatus.Archived);
        Diploma other = CreateDiploma(Guid.NewGuid(), DefenceSessionStatus.Active);
        db.DiplomaTopicVersions.AddRange(
            Version(active, TopicVersionStatus.PendingSupervisor, 1),
            Version(active, TopicVersionStatus.PendingHead, 2),
            Version(archived, TopicVersionStatus.PendingSupervisor, 1),
            Version(archived, TopicVersionStatus.PendingHead, 2),
            Version(other, TopicVersionStatus.PendingSupervisor, 1));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        ITopicVersionQueries queries = new TopicVersionQueries(db);

        var supervisorQueue = await queries.ListPendingSupervisorReviewAsync(supervisor);
        var headQueue = await queries.ListPendingHeadReviewAsync([active.DefenceSessionId, archived.DefenceSessionId]);

        Assert.Equal(active.Id, Assert.Single(supervisorQueue).DiplomaId);
        Assert.Equal(active.Id, Assert.Single(headQueue).DiplomaId);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Empty(await queries.ListPendingHeadReviewAsync([]));
    }

    [Fact]
    public async Task GetApprovedTitlesAsync_MultipleVersions_ReturnsLatestApprovedOnly()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Diploma diploma = CreateDiploma(Guid.NewGuid(), DefenceSessionStatus.Active);
        db.DiplomaTopicVersions.AddRange(
            Version(diploma, TopicVersionStatus.Approved, 1),
            Version(diploma, TopicVersionStatus.Approved, 2),
            Version(diploma, TopicVersionStatus.PendingHead, 3));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        ITopicVersionQueries queries = new TopicVersionQueries(db);

        var titles = await queries.GetApprovedTitlesAsync([diploma.Id]);
        var statuses = await queries.GetLatestStatusesAsync([diploma.Id]);

        Assert.Equal("Version 2", titles[diploma.Id]);
        Assert.Equal(TopicVersionStatus.PendingHead, statuses[diploma.Id]);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Empty(await queries.GetApprovedTitlesAsync([]));
    }

    private static Diploma CreateDiploma(Guid supervisor, DefenceSessionStatus status)
    {
        Guid sessionId = Guid.NewGuid();
        return new Diploma
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisor,
            DefenceSessionId = sessionId,
            DefenceSession = new DefenceSession { Id = sessionId, Status = status },
        };
    }

    private static DiplomaTopicVersion Version(Diploma diploma, TopicVersionStatus status, int number) => new()
    {
        Id = Guid.NewGuid(),
        Diploma = diploma,
        DiplomaId = diploma.Id,
        Status = status,
        VersionNumber = number,
        Title = $"Version {number}",
    };
}
