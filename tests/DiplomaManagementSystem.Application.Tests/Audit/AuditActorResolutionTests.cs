using DiplomaManagementSystem.Application.Audit;
using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Audit;

public sealed class AuditActorResolutionTests
{
    [Fact]
    public async Task WriteCurrentAsync_ActorPresent_ResolvesNameAndStagesLog()
    {
        Guid actor = Guid.NewGuid();
        Guid entity = Guid.NewGuid();
        using ApplicationDbContext db = CreateContext();
        db.Users.Add(new ApplicationUser { Id = actor, FullName = "Test Actor" });
        await db.SaveChangesAsync();
        AuditLogWriter writer = new(db, new Actor(actor));

        await writer.WriteCurrentAsync("Diploma", entity, "Update", "old", "new", null);

        AuditLog log = Assert.Single(db.AuditLogs.Local);
        Assert.Equal(actor, log.PerformedById);
        Assert.Equal("Test Actor", log.ActorNameSnapshot);
        Assert.Equal(entity, log.EntityId);
        Assert.Equal("old", log.OldValue);
        Assert.Equal("new", log.NewValue);
        Assert.StartsWith("live:", log.SourceKey);
    }

    [Fact]
    public async Task WriteCurrentAsync_NoActor_DoesNotStageLog()
    {
        using ApplicationDbContext db = CreateContext();
        AuditLogWriter writer = new(db, new Actor(null));

        await writer.WriteCurrentAsync("Diploma", Guid.NewGuid(), "Update", null, null, null);

        Assert.Empty(db.AuditLogs.Local);
    }

    private static ApplicationDbContext CreateContext() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private sealed class Actor(Guid? id) : IAuditActorAccessor
    {
        public Guid? CurrentActorId => id;
        public string? CurrentActorName => null;
    }
}
