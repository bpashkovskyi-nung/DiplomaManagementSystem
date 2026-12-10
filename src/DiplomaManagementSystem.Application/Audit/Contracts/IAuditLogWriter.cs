namespace DiplomaManagementSystem.Application.Audit.Contracts;

public interface IAuditLogWriter
{
    Task WriteAsync(AuditLogEntry entry, CancellationToken cancellationToken = default);

    Task WriteCurrentAsync(
        string entityType,
        Guid entityId,
        string action,
        string? oldValue,
        string? newValue,
        Guid? defenceSessionId,
        CancellationToken cancellationToken = default);
}

public sealed record AuditLogEntry(
    Guid PerformedById,
    string EntityType,
    Guid EntityId,
    string Action,
    string? OldValue,
    string? NewValue,
    Guid? DefenceSessionId,
    string Provenance = "Live",
    string Confidence = "Exact",
    string? SourceKey = null,
    string? ActorNameSnapshot = null);
