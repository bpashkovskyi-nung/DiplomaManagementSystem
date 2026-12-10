using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.AdminPreview;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.ViewComponents;

public sealed class SuperAdminNavViewComponent(
    IAdminPreviewService adminPreviewService,
    IOptions<FeatureFlagsOptions> featureFlags) : ViewComponent
{
    public IViewComponentResult Invoke()
    {
        if (!featureFlags.Value.MultiTenant
            || User.Identity?.IsAuthenticated != true
            || !UserClaimsPrincipal.IsInRole(RoleNames.SuperAdmin))
        {
            return Content(string.Empty);
        }

        if (!AdminPreviewModeRules.CanShowAreaNav(adminPreviewService, HttpContext, UserClaimsPrincipal, "SuperAdmin"))
        {
            return Content(string.Empty);
        }

        return View();
    }
}
