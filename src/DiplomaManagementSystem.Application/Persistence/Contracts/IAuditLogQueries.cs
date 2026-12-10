using DiplomaManagementSystem.Application.Admin.ActivityLog.Dtos;

namespace DiplomaManagementSystem.Application.Persistence.Contracts;

public interface IAuditLogQueries
{
    Task<ActivityLogPageDto> GetPageAsync(
        Guid departmentId,
        bool includeUnscoped,
        ActivityLogFilterDto filter,
        CancellationToken cancellationToken = default);
}
