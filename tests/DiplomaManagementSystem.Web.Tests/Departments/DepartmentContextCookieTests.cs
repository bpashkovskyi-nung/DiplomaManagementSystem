using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class DepartmentContextCookieTests
{
    [Fact]
    public void CurrentDepartmentId_ItemsOverrideCookie()
    {
        DepartmentOptions options = new();
        Guid selected = Guid.NewGuid();
        DefaultHttpContext http = new();
        http.Request.Headers.Cookie = options.SelectedDepartmentCookieName + "=" + Guid.NewGuid();
        http.Items[DepartmentContextKeys.SelectedDepartmentId] = selected;
        DepartmentContextAccessor accessor = Create(http, options);

        Assert.Equal(selected, accessor.CurrentDepartmentId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CurrentDepartmentId_CookieMustContainValidGuid(bool valid)
    {
        DepartmentOptions options = new();
        Guid id = Guid.NewGuid();
        DefaultHttpContext http = new();
        http.Request.Headers.Cookie = options.SelectedDepartmentCookieName + "=" + (valid ? id.ToString() : "invalid");

        Assert.Equal(valid ? id : null, Create(http, options).CurrentDepartmentId);
    }

    [Fact]
    public void Impersonation_ItemsOrCookieIndicatesSelection()
    {
        DepartmentOptions options = new();
        DefaultHttpContext http = new();
        DepartmentContextAccessor accessor = Create(http, options);
        Assert.False(accessor.IsSuperAdminImpersonating);
        http.Items[DepartmentContextKeys.SuperAdminImpersonating] = true;
        Assert.True(accessor.IsSuperAdminImpersonating);

        DefaultHttpContext cookieContext = new();
        cookieContext.Request.Headers.Cookie = options.ImpersonationCookieName + "=value";
        Assert.True(Create(cookieContext, options).IsSuperAdminImpersonating);
    }

    [Fact]
    public void MissingHttpContext_HasNoSelectionOrImpersonation()
    {
        DepartmentContextAccessor accessor = new(new HttpContextAccessor(), Options.Create(new DepartmentOptions()));
        Assert.Null(accessor.CurrentDepartmentId);
        Assert.False(accessor.IsSuperAdminImpersonating);
    }

    private static DepartmentContextAccessor Create(HttpContext http, DepartmentOptions options) =>
        new(new HttpContextAccessor { HttpContext = http }, Options.Create(options));
}
