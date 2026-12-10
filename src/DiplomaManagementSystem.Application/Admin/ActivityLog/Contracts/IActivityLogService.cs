using DiplomaManagementSystem.Application.Admin.ActivityLog.Dtos;

namespace DiplomaManagementSystem.Application.Admin.ActivityLog.Contracts;

public interface IActivityLogService
{
    Task<ActivityLogPageDto> GetPageAsync(
        Guid departmentId,
        bool includeUnscoped,
        ActivityLogFilterDto filter,
        CancellationToken cancellationToken = default);
}
