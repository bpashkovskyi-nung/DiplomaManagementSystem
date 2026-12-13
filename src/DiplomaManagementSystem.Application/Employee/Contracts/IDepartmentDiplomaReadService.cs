using DiplomaManagementSystem.Application.Employee.Dtos;

namespace DiplomaManagementSystem.Application.Employee.Contracts;

public interface IDepartmentDiplomaReadService
{
    Task<DepartmentDiplomaTimelineDto?> GetTimelineAsync(
        Guid employeeId,
        Guid diplomaId,
        CancellationToken cancellationToken = default);
}
