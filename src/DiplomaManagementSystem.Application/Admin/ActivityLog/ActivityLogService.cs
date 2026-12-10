using DiplomaManagementSystem.Application.Admin.ActivityLog.Contracts;
using DiplomaManagementSystem.Application.Admin.ActivityLog.Dtos;
using DiplomaManagementSystem.Application.Persistence.Contracts;

namespace DiplomaManagementSystem.Application.Admin.ActivityLog;

internal sealed class ActivityLogService(IAuditLogQueries auditLogQueries) : IActivityLogService
{
    public Task<ActivityLogPageDto> GetPageAsync(
        Guid departmentId,
        bool includeUnscoped,
        ActivityLogFilterDto filter,
        CancellationToken cancellationToken = default) =>
        auditLogQueries.GetPageAsync(
            departmentId,
            includeUnscoped,
            filter,
            cancellationToken);
}
