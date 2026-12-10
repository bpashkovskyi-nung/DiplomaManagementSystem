using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.AdminPreview;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.ViewComponents;

public sealed class AdminNavViewComponent(
    IAdminPreviewService adminPreviewService,
    IDepartmentContext departmentContext,
    IOptions<FeatureFlagsOptions> featureFlags) : ViewComponent
{
    public IViewComponentResult Invoke()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Content(string.Empty);
        }

        bool canShow = UserClaimsPrincipal.IsInRole(RoleNames.Admin)
                       || (UserClaimsPrincipal.IsInRole(RoleNames.SuperAdmin)
                           && (departmentContext.IsSuperAdminImpersonating || !featureFlags.Value.MultiTenant));

        if (!canShow)
        {
            return Content(string.Empty);
        }

        if (!AdminPreviewModeRules.CanShowAreaNav(adminPreviewService, HttpContext, UserClaimsPrincipal, "Admin"))
        {
            return Content(string.Empty);
        }

        return View();
    }
}
