using DiplomaManagementSystem.Application.Audit;
using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Audit;

public sealed class AuditLogWriterTests
{
    [Fact]
    public async Task WriteAsync_PersistsProvenanceAndSourceKey()
    {
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using ApplicationDbContext dbContext = new(options);

        AuditLogWriter writer = new(dbContext, new NullAuditActorAccessor());
        Guid actorId = Guid.NewGuid();
        Guid entityId = Guid.NewGuid();

        await writer.WriteAsync(
            new AuditLogEntry(
                actorId,
                nameof(Diploma),
                entityId,
                "TestAction",
                "old",
                "new",
                null,
                "HistoricalExact",
                "Exact",
                "test:source-key",
                "Тестовий актор"));
        await dbContext.SaveChangesAsync();

        AuditLog log = await dbContext.AuditLogs.SingleAsync();
        Assert.Equal(actorId, log.PerformedById);
        Assert.Equal("HistoricalExact", log.Provenance);
        Assert.Equal("Exact", log.Confidence);
        Assert.Equal("test:source-key", log.SourceKey);
        Assert.Equal("Тестовий актор", log.ActorNameSnapshot);
    }
}
