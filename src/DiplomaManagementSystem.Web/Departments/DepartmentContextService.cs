using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Exceptions;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Departments;

internal sealed class DepartmentContextService(
    IDepartmentContext departmentContext,
    IDepartmentSessionService departmentSessionService,
    IDepartmentAuthorizationService departmentAuthorization,
    IApplicationDbContext dbContext,
    IOptions<FeatureFlagsOptions> featureFlags,
    IOptions<OrganizationOptions> organizationOptions) : IDepartmentContextService
{
    public bool CanAccessAdminArea(ClaimsPrincipal user) =>
        user.IsInRole(RoleNames.Admin)
        || (user.IsInRole(RoleNames.SuperAdmin)
            && (departmentContext.IsSuperAdminImpersonating || !featureFlags.Value.MultiTenant));

    public async Task<IReadOnlyList<DepartmentSelectOption>> GetAdminSelectOptionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Guid> departmentIds =
            await departmentAuthorization.GetAdminDepartmentIdsAsync(userId, cancellationToken);

        if (departmentIds.Count == 0
            && departmentContext.IsSuperAdminImpersonating
            && departmentContext.CurrentDepartmentId is Guid impersonatedDepartmentId
            && await departmentAuthorization.IsSuperAdminAsync(userId, cancellationToken))
        {
            return await LoadOptionsAsync([impersonatedDepartmentId], cancellationToken);
        }

        if (departmentIds.Count == 0
            && !featureFlags.Value.MultiTenant
            && await departmentAuthorization.IsSuperAdminAsync(userId, cancellationToken)
            && await ResolveDefaultDepartmentIdAsync(cancellationToken) is Guid defaultDepartmentId)
        {
            return await LoadOptionsAsync([defaultDepartmentId], cancellationToken);
        }

        return await LoadOptionsAsync(departmentIds, cancellationToken);
    }

    public async Task<IReadOnlyList<DepartmentSelectOption>> GetEmployeeSelectOptionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Guid> departmentIds =
            await departmentAuthorization.GetEmployeeDepartmentIdsAsync(userId, cancellationToken);

        return await LoadOptionsAsync(departmentIds, cancellationToken);
    }

    public async Task<IActionResult?> EnsureAdminContextAsync(
        HttpContext httpContext,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (!CanAccessAdminArea(httpContext.User))
        {
            return new ForbidResult();
        }

        if (!featureFlags.Value.MultiTenant
            && httpContext.User.IsInRole(RoleNames.SuperAdmin)
            && departmentContext.CurrentDepartmentId is null
            && await ResolveDefaultDepartmentIdAsync(cancellationToken) is Guid defaultDepartmentId)
        {
            departmentSessionService.SetSelectedDepartment(
                httpContext,
                defaultDepartmentId,
                superAdminImpersonating: true);
        }

        if (departmentContext.CurrentDepartmentId is Guid currentDepartmentId)
        {
            try
            {
                await EnsureAdminDepartmentAccessAsync(userId, currentDepartmentId, cancellationToken);
                return null;
            }
            catch (DomainException)
            {
                departmentSessionService.ClearSelectedDepartment(httpContext);
            }
        }

        IReadOnlyList<DepartmentSelectOption> options =
            await GetAdminSelectOptionsAsync(userId, cancellationToken);

        if (options.Count == 0)
        {
            return new ForbidResult();
        }

        if (options.Count == 1 || !featureFlags.Value.MultiTenant)
        {
            Guid departmentId = options[0].Id;
            IReadOnlyList<Guid> assignments =
                await departmentAuthorization.GetAdminDepartmentIdsAsync(userId, cancellationToken);
            bool impersonating = await departmentAuthorization.IsSuperAdminAsync(userId, cancellationToken)
                                 && !assignments.Contains(departmentId);
            departmentSessionService.SetSelectedDepartment(
                httpContext,
                departmentId,
                superAdminImpersonating: impersonating);
            return null;
        }

        return new RedirectToActionResult(
            "Select",
            "Department",
            new { area = "Admin" });
    }

    public async Task<IActionResult?> EnsureEmployeeContextAsync(
        HttpContext httpContext,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (departmentContext.CurrentDepartmentId is Guid currentDepartmentId)
        {
            try
            {
                await departmentAuthorization.EnsureDepartmentEmployeeAccessAsync(
                    userId,
                    currentDepartmentId,
                    cancellationToken);
                return null;
            }
            catch (DomainException)
            {
                departmentSessionService.ClearSelectedDepartment(httpContext);
            }
        }

        IReadOnlyList<DepartmentSelectOption> options =
            await GetEmployeeSelectOptionsAsync(userId, cancellationToken);

        if (options.Count == 0)
        {
            return new ForbidResult();
        }

        if (options.Count == 1 || !featureFlags.Value.MultiTenant)
        {
            departmentSessionService.SetSelectedDepartment(httpContext, options[0].Id);
            return null;
        }

        return new RedirectToActionResult(
            "Select",
            "Department",
            new { area = "Employee" });
    }

    public async Task SetAdminDepartmentAsync(
        HttpContext httpContext,
        Guid userId,
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        await EnsureAdminDepartmentAccessAsync(userId, departmentId, cancellationToken);

        IReadOnlyList<Guid> assignments =
            await departmentAuthorization.GetAdminDepartmentIdsAsync(userId, cancellationToken);
        bool impersonating = await departmentAuthorization.IsSuperAdminAsync(userId, cancellationToken)
                             && !assignments.Contains(departmentId);

        departmentSessionService.SetSelectedDepartment(
            httpContext,
            departmentId,
            superAdminImpersonating: impersonating);
    }

    public async Task SetEmployeeDepartmentAsync(
        HttpContext httpContext,
        Guid userId,
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        await departmentAuthorization.EnsureDepartmentEmployeeAccessAsync(userId, departmentId, cancellationToken);
        departmentSessionService.SetSelectedDepartment(httpContext, departmentId);
    }

    private async Task EnsureAdminDepartmentAccessAsync(
        Guid userId,
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> assignments =
            await departmentAuthorization.GetAdminDepartmentIdsAsync(userId, cancellationToken);

        if (assignments.Contains(departmentId))
        {
            return;
        }

        if (!featureFlags.Value.MultiTenant
            && await departmentAuthorization.IsSuperAdminAsync(userId, cancellationToken))
        {
            return;
        }

        if (departmentContext.IsSuperAdminImpersonating
            && await departmentAuthorization.IsSuperAdminAsync(userId, cancellationToken))
        {
            return;
        }

        await departmentAuthorization.EnsureDepartmentAdminAccessAsync(userId, departmentId, cancellationToken);
    }

    private async Task<Guid?> ResolveDefaultDepartmentIdAsync(CancellationToken cancellationToken)
    {
        string configuredName = organizationOptions.Value.DepartmentName.Trim();
        if (string.IsNullOrWhiteSpace(configuredName))
        {
            configuredName = "комп'ютерних систем і мереж";
        }

        Guid? exact = await dbContext.Departments
            .AsNoTracking()
            .Where(department => department.IsActive && department.Name == configuredName)
            .Select(department => (Guid?)department.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (exact.HasValue)
        {
            return exact;
        }

        const string marker = "комп'ютерних систем";
        List<DepartmentNameRow> departments = await dbContext.Departments
            .AsNoTracking()
            .Where(department => department.IsActive)
            .Select(department => new DepartmentNameRow(department.Id, department.Name))
            .ToListAsync(cancellationToken);

        return departments
            .Where(department => department.Name.Contains(marker, StringComparison.OrdinalIgnoreCase))
            .OrderBy(department => department.Name, StringComparer.OrdinalIgnoreCase)
            .Select(department => (Guid?)department.Id)
            .FirstOrDefault();
    }

    private async Task<IReadOnlyList<DepartmentSelectOption>> LoadOptionsAsync(
        IReadOnlyList<Guid> departmentIds,
        CancellationToken cancellationToken)
    {
        if (departmentIds.Count == 0)
        {
            return [];
        }

        return await dbContext.Departments
            .AsNoTracking()
            .Where(department => departmentIds.Contains(department.Id) && department.IsActive)
            .Join(
                dbContext.Faculties.AsNoTracking(),
                department => department.FacultyId,
                faculty => faculty.Id,
                (department, faculty) => new { department, faculty })
            .OrderBy(item => item.faculty.Name)
            .ThenBy(item => item.department.Name)
            .Select(item => new DepartmentSelectOption(
                item.department.Id,
                item.faculty.Name + " — " + item.department.Name))
            .ToListAsync(cancellationToken);
    }

    private sealed record DepartmentNameRow(Guid Id, string Name);
}
