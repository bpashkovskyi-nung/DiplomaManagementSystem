using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Audit;

internal sealed class AuditLogWriter(
    IApplicationDbContext dbContext,
    IAuditActorAccessor auditActorAccessor) : IAuditLogWriter
{
    public async Task WriteAsync(AuditLogEntry entry, CancellationToken cancellationToken = default)
    {
        string? actorName = entry.ActorNameSnapshot;
        if (actorName is null)
        {
            actorName = await dbContext.Users
                .AsNoTracking()
                .Where(user => user.Id == entry.PerformedById)
                .Select(user => user.FullName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityType = entry.EntityType,
            EntityId = entry.EntityId,
            Action = entry.Action,
            OldValue = entry.OldValue,
            NewValue = entry.NewValue,
            PerformedById = entry.PerformedById,
            ActorNameSnapshot = actorName,
            PerformedAt = DateTimeOffset.UtcNow,
            DefenceSessionId = entry.DefenceSessionId,
            Provenance = entry.Provenance,
            Confidence = entry.Confidence,
            SourceKey = entry.SourceKey ?? $"live:{Guid.NewGuid():N}",
        });

    }

    public Task WriteCurrentAsync(
        string entityType,
        Guid entityId,
        string action,
        string? oldValue,
        string? newValue,
        Guid? defenceSessionId,
        CancellationToken cancellationToken = default)
    {
        if (auditActorAccessor.CurrentActorId is not Guid actorId)
        {
            return Task.CompletedTask;
        }

        return WriteAsync(
            new AuditLogEntry(
                actorId,
                entityType,
                entityId,
                action,
                oldValue,
                newValue,
                defenceSessionId),
            cancellationToken);
    }
}
