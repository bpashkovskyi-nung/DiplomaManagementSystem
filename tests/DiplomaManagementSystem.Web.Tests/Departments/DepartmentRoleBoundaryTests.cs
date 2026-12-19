using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class DepartmentRoleBoundaryTests
{
    [Theory]
    [InlineData(RoleNames.Admin, true, false, true)]
    [InlineData(RoleNames.SuperAdmin, true, false, false)]
    [InlineData(RoleNames.SuperAdmin, true, true, true)]
    [InlineData(RoleNames.SuperAdmin, false, false, true)]
    [InlineData(RoleNames.Employee, false, false, false)]
    public void CanAccessAdminArea_RespectsTenantAndImpersonation(
        string role, bool multiTenant, bool impersonating, bool expected)
    {
        DefaultHttpContext http = new();
        if (impersonating)
        {
            http.Items[DepartmentContextKeys.SuperAdminImpersonating] = true;
        }
        DepartmentContextAccessor context = new(new HttpContextAccessor { HttpContext = http }, Microsoft.Extensions.Options.Options.Create(new DepartmentOptions()));
        DepartmentContextService service = new(context, null!, null!, null!,
            Microsoft.Extensions.Options.Options.Create(new FeatureFlagsOptions { MultiTenant = multiTenant }),
            Microsoft.Extensions.Options.Options.Create(new OrganizationOptions()));
        ClaimsPrincipal user = new(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"));

        Assert.Equal(expected, service.CanAccessAdminArea(user));
    }
}
