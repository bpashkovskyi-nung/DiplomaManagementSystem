using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class DocumentQueryScopeTests
{
    [Fact]
    public async Task LatestWorkAndNextVersion_IgnoreOtherKindsAndDiplomas()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid diploma = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        db.DiplomaDocuments.AddRange(
            new DiplomaDocument { Id = Guid.NewGuid(), DiplomaId = diploma, Kind = DiplomaDocumentKind.StudentWork, VersionNumber = 1 },
            new DiplomaDocument { Id = Guid.NewGuid(), DiplomaId = diploma, Kind = DiplomaDocumentKind.StudentWork, VersionNumber = 3 },
            new DiplomaDocument { Id = Guid.NewGuid(), DiplomaId = diploma, Kind = DiplomaDocumentKind.ExternalReview, VersionNumber = 8 },
            new DiplomaDocument { Id = Guid.NewGuid(), DiplomaId = other, Kind = DiplomaDocumentKind.StudentWork, VersionNumber = 9 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        IDiplomaDocumentQueries queries = new DiplomaDocumentQueries(db);

        Assert.Equal(4, await queries.GetNextVersionNumberAsync(diploma, DiplomaDocumentKind.StudentWork));
        Assert.Equal(1, await queries.GetNextVersionNumberAsync(Guid.NewGuid(), DiplomaDocumentKind.StudentWork));
        Assert.Equal(3, (await queries.GetLatestStudentWorkByDiplomaIdsAsync([diploma]))[diploma].VersionNumber);
        Assert.Empty(await queries.GetLatestStudentWorkByDiplomaIdsAsync([]));
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
