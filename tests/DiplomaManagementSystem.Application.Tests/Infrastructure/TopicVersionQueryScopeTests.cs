using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Infrastructure;

public sealed class TopicVersionQueryScopeTests
{
    [Fact]
    public async Task LatestAndApprovedQueries_ReturnLatestMatchingVersionOnly()
    {
        using ApplicationDbContext db = new(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid diplomaId = Guid.NewGuid();
        Guid otherId = Guid.NewGuid();
        db.DiplomaTopicVersions.AddRange(
            Version(diplomaId, 1, TopicVersionStatus.Approved, "first"),
            Version(diplomaId, 2, TopicVersionStatus.Approved, "second"),
            Version(diplomaId, 3, TopicVersionStatus.PendingSupervisor, "pending"),
            Version(otherId, 9, TopicVersionStatus.Approved, "other"));
        await db.SaveChangesAsync();
        TopicVersionQueries queries = new(db);

        Assert.Equal(3, (await queries.GetLatestAsync(diplomaId))?.VersionNumber);
        var statuses = await queries.GetLatestStatusesAsync([diplomaId]);
        Assert.Equal(TopicVersionStatus.PendingSupervisor, Assert.Single(statuses).Value);
        var titles = await queries.GetApprovedTitlesAsync([diplomaId]);
        Assert.Equal("second", Assert.Single(titles).Value);
        Assert.Empty(await queries.GetLatestStatusesAsync([]));
        Assert.Empty(await queries.GetApprovedTitlesAsync([]));
    }

    [Fact]
    public async Task PendingHeadReview_OnlyActiveSelectedSessions_OrdersBySubmission()
    {
        using ApplicationDbContext db = new(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        DefenceSession active = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Active };
        DefenceSession archived = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Archived };
        Diploma first = new() { Id = Guid.NewGuid(), DefenceSessionId = active.Id, DefenceSession = active };
        Diploma second = new() { Id = Guid.NewGuid(), DefenceSessionId = archived.Id, DefenceSession = archived };
        DiplomaTopicVersion early = Version(first.Id, 1, TopicVersionStatus.PendingHead, "early");
        DiplomaTopicVersion late = Version(first.Id, 2, TopicVersionStatus.PendingHead, "late");
        early.SubmittedAt = DateTimeOffset.UnixEpoch;
        late.SubmittedAt = DateTimeOffset.UnixEpoch.AddDays(1);
        db.Diplomas.AddRange(first, second);
        db.DiplomaTopicVersions.AddRange(late, early, Version(second.Id, 1, TopicVersionStatus.PendingHead, "archived"));
        await db.SaveChangesAsync();
        TopicVersionQueries queries = new(db);

        Assert.Empty(await queries.ListPendingHeadReviewAsync([]));
        var versions = await queries.ListPendingHeadReviewAsync([active.Id, archived.Id]);
        Assert.Equal(new[] { early.Id, late.Id }, versions.Select(version => version.Id));
    }

    private static DiplomaTopicVersion Version(Guid diplomaId, int number, TopicVersionStatus status, string title) =>
        new() { Id = Guid.NewGuid(), DiplomaId = diplomaId, VersionNumber = number, Status = status, Title = title };
}
