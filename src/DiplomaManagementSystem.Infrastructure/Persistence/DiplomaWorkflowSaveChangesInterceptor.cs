using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DiplomaManagementSystem.Infrastructure.Persistence;

internal sealed class DiplomaWorkflowSaveChangesInterceptor(
    DiplomaWorkflowInvariantValidator validator,
    IAuditActorAccessor auditActorAccessor) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        Validate(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Validate(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Validate(DbContext? context)
    {
        if (context is ApplicationDbContext dbContext)
        {
            dbContext.ValidateWorkflowInvariants(validator);
            AddLifecycleAuditEntries(dbContext);
            AddGenericAuditEntries(dbContext);
        }
    }

    private void AddLifecycleAuditEntries(ApplicationDbContext dbContext)
    {
        Guid? actorId = auditActorAccessor.CurrentActorId;

        List<EntityEntry<Diploma>> entries = dbContext.ChangeTracker.Entries<Diploma>()
            .Where(entry => entry.State == EntityState.Modified && entry.Property(d => d.LifecycleStatus).IsModified)
            .ToList();

        foreach (EntityEntry<Diploma> entry in entries)
        {
            PropertyEntry<Diploma, Domain.Enums.DiplomaLifecycleStatus> status = entry.Property(d => d.LifecycleStatus);
            if (status.OriginalValue == status.CurrentValue)
            {
                continue;
            }

            dbContext.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                EntityType = nameof(Diploma),
                EntityId = entry.Entity.Id,
                Action = "ChangeLifecycleStatus",
                OldValue = status.OriginalValue.ToString(),
                NewValue = status.CurrentValue.ToString(),
                PerformedById = actorId,
                ActorNameSnapshot = auditActorAccessor.CurrentActorName,
                PerformedAt = DateTimeOffset.UtcNow,
                DefenceSessionId = entry.Entity.DefenceSessionId,
                Provenance = "Live",
                Confidence = "Exact",
                SourceKey = $"live:{Guid.NewGuid():N}",
            });
        }
    }

    private void AddGenericAuditEntries(ApplicationDbContext dbContext)
    {
        if (auditActorAccessor.CurrentActorId is not Guid actorId)
        {
            return;
        }

        HashSet<(string EntityType, Guid EntityId)> explicitAuditEntities = dbContext.ChangeTracker
            .Entries<AuditLog>()
            .Where(entry => entry.State == EntityState.Added && entry.Entity.Action != "ChangeLifecycleStatus")
            .Select(entry => (entry.Entity.EntityType, entry.Entity.EntityId))
            .ToHashSet();

        List<EntityEntry> changedEntries = dbContext.ChangeTracker
            .Entries()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(entry => entry.Entity is not AuditLog)
            .ToList();

        foreach (EntityEntry entry in changedEntries)
        {
            Guid? entityId = GetEntityId(entry);
            if (entityId is null
                || explicitAuditEntities.Contains((entry.Metadata.ClrType.Name, entityId.Value)))
            {
                continue;
            }

            string action = entry.State switch
            {
                EntityState.Added => "Create",
                EntityState.Deleted => "Delete",
                _ => "Update",
            };

            (string? oldValue, string? newValue) = BuildValues(entry);
            dbContext.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                EntityType = entry.Metadata.ClrType.Name,
                EntityId = entityId.Value,
                Action = action,
                OldValue = oldValue,
                NewValue = newValue,
                PerformedById = actorId,
                ActorNameSnapshot = auditActorAccessor.CurrentActorName,
                PerformedAt = DateTimeOffset.UtcNow,
                DefenceSessionId = GetDefenceSessionId(entry),
                Provenance = "Live",
                Confidence = "Exact",
                SourceKey = $"live:{Guid.NewGuid():N}",
            });
        }
    }

    private static Guid? GetEntityId(EntityEntry entry)
    {
        IReadOnlyList<IProperty>? keyProperties = entry.Metadata.FindPrimaryKey()?.Properties;
        if (keyProperties is not { Count: 1 })
        {
            return null;
        }

        IProperty key = keyProperties[0];

        object? value = entry.State == EntityState.Deleted
            ? entry.Property(key.Name).OriginalValue
            : entry.Property(key.Name).CurrentValue;

        return value is Guid id && id != Guid.Empty ? id : null;
    }

    private static Guid? GetDefenceSessionId(EntityEntry entry)
    {
        IProperty? property = entry.Metadata.FindProperty("DefenceSessionId");
        object? value = property is null
            ? null
            : entry.Property(property.Name).CurrentValue;

        return value is Guid id && id != Guid.Empty ? id : null;
    }

    private static (string? OldValue, string? NewValue) BuildValues(EntityEntry entry)
    {
        List<string> oldValues = [];
        List<string> newValues = [];

        foreach (PropertyEntry property in entry.Properties)
        {
            if (property.Metadata.IsShadowProperty()
                || property.Metadata.Name is "RowVersion"
                || (entry.State == EntityState.Modified && !property.IsModified))
            {
                continue;
            }

            string propertyName = property.Metadata.Name;
            object? oldValue = property.OriginalValue;
            object? newValue = property.CurrentValue;

            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                newValues.Add($"{propertyName}={newValue}");
            }

            if (entry.State is EntityState.Deleted or EntityState.Modified)
            {
                oldValues.Add($"{propertyName}={oldValue}");
            }
        }

        return (
            oldValues.Count == 0 ? null : string.Join("; ", oldValues),
            newValues.Count == 0 ? null : string.Join("; ", newValues));
    }

}
