using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Areas.Employee;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.ViewComponents;

public sealed class EmployeeNavViewComponent(
    IAdminPreviewService adminPreviewService,
    IDepartmentContext departmentContext,
    IDepartmentAuthorizationService departmentAuthorization,
    IEmployeeHomeService employeeHomeService) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (User.Identity?.IsAuthenticated != true || !User.IsInRole(RoleNames.Employee))
        {
            return Content(string.Empty);
        }

        if (!AdminPreviewModeRules.CanShowAreaNav(adminPreviewService, HttpContext, UserClaimsPrincipal, "Employee"))
        {
            return Content(string.Empty);
        }

        string? userIdValue = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdValue is null || !Guid.TryParse(userIdValue, out Guid userId))
        {
            return Content(string.Empty);
        }

        string controller = ViewContext.RouteData.Values["controller"]?.ToString() ?? string.Empty;
        string action = ViewContext.RouteData.Values["action"]?.ToString() ?? string.Empty;
        string? area = ViewContext.RouteData.Values["area"]?.ToString();
        if (string.Equals(area, "Employee", StringComparison.OrdinalIgnoreCase)
            && string.Equals(controller, "Department", StringComparison.OrdinalIgnoreCase)
            && string.Equals(action, "Select", StringComparison.OrdinalIgnoreCase))
        {
            return View(Array.Empty<EmployeeSidebarGroup>());
        }

        IReadOnlyList<Guid> departmentIds = await departmentAuthorization.GetEmployeeDepartmentIdsAsync(
            userId,
            HttpContext.RequestAborted);
        bool hasDepartment = departmentContext.CurrentDepartmentId is Guid selectedDepartmentId
            ? departmentIds.Contains(selectedDepartmentId)
            : departmentIds.Count == 1;
        if (!hasDepartment)
        {
            return View(Array.Empty<EmployeeSidebarGroup>());
        }

        EmployeeHomeDto home = await employeeHomeService.GetSidebarAsync(userId, HttpContext.RequestAborted);
        IReadOnlyList<EmployeeSidebarGroup> groups = EmployeeRoleNavigationBuilder.BuildSidebar(
            home,
            string.Equals(area, "Employee", StringComparison.OrdinalIgnoreCase) ? controller : string.Empty,
            action);
        return View(groups);
    }
}
