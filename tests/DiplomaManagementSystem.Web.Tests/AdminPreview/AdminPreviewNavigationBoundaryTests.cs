using System.Security.Claims;

using DiplomaManagementSystem.Web.AdminPreview;

using Microsoft.AspNetCore.Http;

namespace DiplomaManagementSystem.Web.Tests.AdminPreview;

public sealed class AdminPreviewNavigationBoundaryTests
{
    [Theory]
    [InlineData(-1, AdminPreviewMode.Admin)]
    [InlineData(999, AdminPreviewMode.Admin)]
    [InlineData((int)AdminPreviewMode.Employee, AdminPreviewMode.Employee)]
    [InlineData((int)AdminPreviewMode.SuperAdmin, AdminPreviewMode.SuperAdmin)]
    public void FromStoredValue_InvalidOrValidMode_ReturnsSafeMode(int stored, AdminPreviewMode expected)
    {
        Assert.Equal(expected, AdminPreviewModeRules.FromStoredValue(stored));
    }

    [Theory]
    [InlineData(AdminPreviewMode.Employee, "Employee", true)]
    [InlineData(AdminPreviewMode.Employee, "Secretary", true)]
    [InlineData(AdminPreviewMode.Employee, "Student", true)]
    [InlineData(AdminPreviewMode.Employee, "Admin", false)]
    [InlineData(AdminPreviewMode.Employee, "SuperAdmin", false)]
    public void CanShowAreaNav_WhenImpersonating_ExposesOnlyUserSurfaces(
        AdminPreviewMode mode, string area, bool expected)
    {
        DefaultHttpContext context = new();
        Preview preview = new(mode);

        Assert.Equal(expected, AdminPreviewModeRules.CanShowAreaNav(preview, context, context.User, area));
    }

    [Theory]
    [InlineData(AdminPreviewMode.Employee, "Employee", true)]
    [InlineData(AdminPreviewMode.Employee, "Secretary", false)]
    [InlineData(AdminPreviewMode.Secretary, "Employee", false)]
    [InlineData(AdminPreviewMode.Secretary, "Secretary", true)]
    [InlineData(AdminPreviewMode.Student, "Student", true)]
    [InlineData((AdminPreviewMode)999, "Admin", false)]
    public void IsValidReturnUrlArea_RequiresMatchingMode(AdminPreviewMode mode, string area, bool expected)
    {
        Assert.Equal(expected, AdminPreviewModeRules.IsValidReturnUrlArea(area, mode));
    }

    private sealed class Preview(AdminPreviewMode mode) : IAdminPreviewService
    {
        public AdminPreviewMode GetMode(HttpContext httpContext, ClaimsPrincipal? user = null) => mode;
        public void SetMode(HttpContext httpContext, AdminPreviewMode value) => throw new NotSupportedException();
        public Guid? GetImpersonatedUserId(HttpContext httpContext, ClaimsPrincipal? user = null) => Guid.Empty;
        public void SetImpersonatedUserId(HttpContext httpContext, Guid userId) => throw new NotSupportedException();
        public void ClearImpersonation(HttpContext httpContext) => throw new NotSupportedException();
        public bool RequiresImpersonation(AdminPreviewMode value) => true;
        public bool HasImpersonation(HttpContext httpContext, ClaimsPrincipal? user = null) => true;
        public bool IsAdmin(ClaimsPrincipal user, HttpContext? httpContext = null) => true;
        public bool IsActivePreview(HttpContext httpContext) => true;
        public string GetModeDisplayName(AdminPreviewMode value) => value.ToString();
    }
}
