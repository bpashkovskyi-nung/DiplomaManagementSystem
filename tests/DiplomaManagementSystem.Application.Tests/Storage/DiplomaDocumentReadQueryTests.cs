using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Storage;

public sealed class DiplomaDocumentReadQueryTests
{
    [Fact]
    public async Task ReadQueries_IsolateDiplomaAndKind_AndSelectLatestVersion()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid diploma = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid latest = Guid.NewGuid();
        db.DiplomaDocuments.AddRange(
            new DiplomaDocument { Id = Guid.NewGuid(), DiplomaId = diploma, Kind = DiplomaDocumentKind.StudentWork, VersionNumber = 1 },
            new DiplomaDocument { Id = latest, DiplomaId = diploma, Kind = DiplomaDocumentKind.StudentWork, VersionNumber = 3 },
            new DiplomaDocument { Id = Guid.NewGuid(), DiplomaId = other, Kind = DiplomaDocumentKind.StudentWork, VersionNumber = 8 });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ChangeTracker.Clear();
        DiplomaDocumentQueries queries = new(db);

        var documents = await queries.ListForDiplomaReadAsync(diploma, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { 1, 3 }, documents.Select(document => document.VersionNumber));
        Assert.Equal(4, await queries.GetNextVersionNumberAsync(diploma, DiplomaDocumentKind.StudentWork, TestContext.Current.CancellationToken));
        Assert.Equal(1, await queries.GetNextVersionNumberAsync(Guid.NewGuid(), DiplomaDocumentKind.StudentWork, TestContext.Current.CancellationToken));
        Assert.True(await queries.HasStudentWorkAsync(diploma, TestContext.Current.CancellationToken));
        Assert.False(await queries.HasStudentWorkAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
        var latestById = await queries.GetLatestStudentWorkByDiplomaIdsAsync([diploma], TestContext.Current.CancellationToken);
        Assert.Equal(latest, Assert.Single(latestById).Value.Id);
        Assert.Empty(await queries.GetLatestStudentWorkByDiplomaIdsAsync([], TestContext.Current.CancellationToken));
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
