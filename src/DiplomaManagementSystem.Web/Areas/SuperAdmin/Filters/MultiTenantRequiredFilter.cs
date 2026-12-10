using DiplomaManagementSystem.Application.Options;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Areas.SuperAdmin.Filters;

internal sealed class MultiTenantRequiredFilter(IOptions<FeatureFlagsOptions> featureFlags) : IAsyncActionFilter
{
    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (featureFlags.Value.MultiTenant)
        {
            return next();
        }

        context.Result = new RedirectToActionResult("Index", "Home", new { area = "Admin" });
        return Task.CompletedTask;
    }
}
