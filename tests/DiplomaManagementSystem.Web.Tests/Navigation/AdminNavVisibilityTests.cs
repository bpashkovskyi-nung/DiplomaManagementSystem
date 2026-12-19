using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.ViewComponents;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class AdminNavVisibilityTests
{
    [Theory]
    [InlineData(false, RoleNames.Admin, false, false, false)]
    [InlineData(true, RoleNames.Employee, false, false, false)]
    [InlineData(true, RoleNames.SuperAdmin, true, false, false)]
    [InlineData(true, RoleNames.SuperAdmin, false, false, true)]
    [InlineData(true, RoleNames.SuperAdmin, true, true, true)]
    [InlineData(true, RoleNames.Admin, true, false, true)]
    public void Invoke_RoleAndTenantContext_ControlVisibility(
        bool authenticated, string role, bool multiTenant, bool impersonating, bool visible)
    {
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], authenticated ? "test" : null)),
        };
        AdminNavViewComponent component = new(
            new Preview(),
            new DepartmentContext(impersonating),
            Options.Create(new FeatureFlagsOptions { MultiTenant = multiTenant }))
        {
            ViewComponentContext = new ViewComponentContext { ViewContext = new ViewContext { HttpContext = http } },
        };

        var result = component.Invoke();
        if (visible)
        {
            Assert.IsType<ViewViewComponentResult>(result);
        }
        else
        {
            Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(result).Content);
        }
    }

    private sealed class Preview : IAdminPreviewService
    {
        public bool IsAdmin(ClaimsPrincipal user, HttpContext? httpContext = null) => false;
        public AdminPreviewMode GetMode(HttpContext httpContext, ClaimsPrincipal? user = null) => AdminPreviewMode.Admin;
        public void SetMode(HttpContext httpContext, AdminPreviewMode mode) => throw new NotSupportedException();
        public Guid? GetImpersonatedUserId(HttpContext httpContext, ClaimsPrincipal? user = null) => null;
        public void SetImpersonatedUserId(HttpContext httpContext, Guid userId) => throw new NotSupportedException();
        public void ClearImpersonation(HttpContext httpContext) => throw new NotSupportedException();
        public bool RequiresImpersonation(AdminPreviewMode mode) => false;
        public bool HasImpersonation(HttpContext httpContext, ClaimsPrincipal? user = null) => false;
        public bool IsActivePreview(HttpContext httpContext) => false;
        public string GetModeDisplayName(AdminPreviewMode mode) => mode.ToString();
    }
    private sealed class DepartmentContext(bool impersonating) : IDepartmentContext
    {
        public Guid? CurrentDepartmentId => null;
        public bool IsSuperAdminImpersonating => impersonating;
    }
}
