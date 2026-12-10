namespace DiplomaManagementSystem.Application.Audit.Contracts;

public interface IAuditActorAccessor
{
    Guid? CurrentActorId { get; }

    string? CurrentActorName { get; }
}
