using DiplomaManagementSystem.Application.Audit.Contracts;

namespace DiplomaManagementSystem.Application.Audit;

internal sealed class NullAuditActorAccessor : IAuditActorAccessor
{
    public Guid? CurrentActorId => null;

    public string? CurrentActorName => null;
}
