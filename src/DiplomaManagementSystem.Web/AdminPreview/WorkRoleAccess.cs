using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Secretary.Contracts;

namespace DiplomaManagementSystem.Web.AdminPreview;

internal static class WorkRoleAccess
{
    public static async Task<bool> CanUseAsync(
        ClaimsPrincipal user,
        AdminPreviewMode mode,
        ISecretaryAccessService secretaryAccessService,
        CancellationToken cancellationToken)
    {
        if (user.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        return mode switch
        {
            AdminPreviewMode.Student => user.IsInRole(RoleNames.Student),
            AdminPreviewMode.Employee => user.IsInRole(RoleNames.Employee),
            AdminPreviewMode.Secretary => user.IsInRole(RoleNames.Employee)
                && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out Guid userId)
                && await secretaryAccessService.IsSecretaryAsync(userId, cancellationToken),
            _ => false,
        };
    }
}
