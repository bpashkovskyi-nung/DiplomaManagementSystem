using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class WorkflowSaveInterceptorTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_ActorPresent_RecordsCreateUpdateAndDelete(bool asyncSave)
    {
        Guid actor = Guid.NewGuid();
        using ApplicationDbContext db = CreateContext(actor);
        Department department = new() { Id = Guid.NewGuid(), FacultyId = Guid.NewGuid(), Name = "Initial" };
        db.Departments.Add(department);
        await SaveAsync(db, asyncSave);

        AuditLog created = Assert.Single(db.AuditLogs);
        Assert.Equal(actor, created.PerformedById);
        Assert.Equal("Test actor", created.ActorNameSnapshot);
        Assert.Equal(nameof(Department), created.EntityType);
        Assert.Equal(department.Id, created.EntityId);
        Assert.Equal("Create", created.Action);
        Assert.Null(created.OldValue);
        Assert.Contains("Name=Initial", created.NewValue);
        Assert.Equal("Live", created.Provenance);
        Assert.Equal("Exact", created.Confidence);

        department.Name = "Updated";
        await SaveAsync(db, asyncSave);
        AuditLog updated = Assert.Single(db.AuditLogs.Where(x => x.Action == "Update"));
        Assert.Equal("Name=Initial", updated.OldValue);
        Assert.Equal("Name=Updated", updated.NewValue);

        db.Departments.Remove(department);
        await SaveAsync(db, asyncSave);
        AuditLog deleted = Assert.Single(db.AuditLogs.Where(x => x.Action == "Delete"));
        Assert.Contains("Name=Updated", deleted.OldValue);
        Assert.Null(deleted.NewValue);
        Assert.Equal(department.Id, deleted.EntityId);
        Assert.Equal(3, db.AuditLogs.Count());
    }

    [Fact]
    public async Task SaveChanges_NoActor_DoesNotCreateGenericAudit()
    {
        using ApplicationDbContext db = CreateContext(null);
        db.Departments.Add(new Department { Id = Guid.NewGuid(), FacultyId = Guid.NewGuid(), Name = "Department" });

        await db.SaveChangesAsync();

        Assert.Empty(db.AuditLogs);
    }

    [Fact]
    public async Task SaveChanges_ExplicitAuditForEntity_DoesNotDuplicate()
    {
        using ApplicationDbContext db = CreateContext(Guid.NewGuid());
        Department department = new() { Id = Guid.NewGuid(), FacultyId = Guid.NewGuid(), Name = "Department" };
        db.Departments.Add(department);
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityType = nameof(Department),
            EntityId = department.Id,
            Action = "Explicit",
            SourceKey = "explicit",
        });

        await db.SaveChangesAsync();

        Assert.Equal("Explicit", Assert.Single(db.AuditLogs).Action);
    }

    [Fact]
    public async Task SaveChanges_InvalidWorkflow_ThrowsBeforeAudit()
    {
        using ApplicationDbContext db = CreateContext(Guid.NewGuid());
        db.Diplomas.Add(new Diploma
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            DefenceSessionId = Guid.NewGuid(),
            LifecycleStatus = DiplomaLifecycleStatus.TopicInReview,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
        });

        await Assert.ThrowsAsync<DomainException>(() => db.SaveChangesAsync());
        Assert.Empty(db.ChangeTracker.Entries<AuditLog>());
    }

    private static ApplicationDbContext CreateContext(Guid? actor)
    {
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(new DiplomaWorkflowSaveChangesInterceptor(
                new DiplomaWorkflowInvariantValidator(), new TestActor(actor)))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static Task<int> SaveAsync(ApplicationDbContext db, bool asyncSave) =>
        asyncSave ? db.SaveChangesAsync() : Task.FromResult(db.SaveChanges());

    private sealed class TestActor(Guid? actor) : IAuditActorAccessor
    {
        public Guid? CurrentActorId => actor;
        public string? CurrentActorName => "Test actor";
    }
}
