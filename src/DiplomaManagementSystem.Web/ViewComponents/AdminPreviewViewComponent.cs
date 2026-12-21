using DiplomaManagementSystem.Application.AdminPreview.Contracts;
using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Models;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.ViewComponents;

public sealed class AdminPreviewViewComponent(
    IAdminPreviewService adminPreviewService,
    IAdminPreviewUserLookup adminPreviewUserLookup,
    IDepartmentContext departmentContext,
    ISecretaryAccessService secretaryAccessService,
    IOptions<FeatureFlagsOptions> featureFlags) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string part = "switcher")
    {
        if (!adminPreviewService.IsAdmin(UserClaimsPrincipal))
        {
            if (part != "switcher")
            {
                return Content(string.Empty);
            }

            List<AdminPreviewMode> roles = [];
            foreach (AdminPreviewMode mode in new[]
                     { AdminPreviewMode.Secretary, AdminPreviewMode.Employee, AdminPreviewMode.Student })
            {
                if (await WorkRoleAccess.CanUseAsync(
                        UserClaimsPrincipal, mode, secretaryAccessService, HttpContext.RequestAborted))
                {
                    roles.Add(mode);
                }
            }

            return roles.Count > 1 ? View("WorkRoles", roles) : Content(string.Empty);
        }

        bool multiTenant = featureFlags.Value.MultiTenant;
        AdminPreviewMode currentMode = adminPreviewService.GetMode(HttpContext);
        IEnumerable<AdminPreviewMode> modes = multiTenant
            ?
            [
                AdminPreviewMode.SuperAdmin,
                AdminPreviewMode.Admin,
                AdminPreviewMode.Secretary,
                AdminPreviewMode.Employee,
                AdminPreviewMode.Student,
            ]
            :
            [
                AdminPreviewMode.Admin,
                AdminPreviewMode.Secretary,
                AdminPreviewMode.Employee,
                AdminPreviewMode.Student,
            ];

        string? impersonatedDisplay = null;
        string? impersonatedEmail = null;
        if (adminPreviewService.GetImpersonatedUserId(HttpContext) is Guid impersonatedUserId)
        {
            AdminPreviewUserProfile? impersonatedUser = await adminPreviewUserLookup.FindAsync(impersonatedUserId);
            impersonatedDisplay = impersonatedUser?.FullName;
            impersonatedEmail = impersonatedUser?.Email;
        }

        bool needsDepartmentSelection = multiTenant
                                        && currentMode == AdminPreviewMode.Admin
                                        && UserClaimsPrincipal.IsInRole(RoleNames.SuperAdmin)
                                        && !departmentContext.IsSuperAdminImpersonating;

        AdminPreviewViewModel model = new()
        {
            CurrentMode = currentMode,
            IsActivePreview = adminPreviewService.IsActivePreview(HttpContext),
            CurrentModeDisplay = adminPreviewService.GetModeDisplayName(currentMode),
            ImpersonatedUserDisplay = impersonatedDisplay,
            ImpersonatedUserEmail = impersonatedEmail,
            RequiresUserSelection = adminPreviewService.RequiresImpersonation(currentMode),
            NeedsDepartmentSelection = needsDepartmentSelection,
            MultiTenantEnabled = multiTenant,
            SelectUserMode = adminPreviewService.RequiresImpersonation(currentMode) ? currentMode : null,
            ReturnUrl = AdminPreviewReturnUrl.Build(HttpContext),
            Options = modes
                .Select(mode => new AdminPreviewOptionViewModel
                {
                    Mode = mode,
                    DisplayName = adminPreviewService.GetModeDisplayName(mode),
                    IsSelected = mode == currentMode,
                })
                .ToList(),
        };

        return part == "banner" ? View("Banner", model) : View("Switcher", model);
    }
}
