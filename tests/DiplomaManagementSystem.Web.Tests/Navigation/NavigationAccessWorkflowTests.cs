using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Departments;
using DiplomaManagementSystem.Web.ViewComponents;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class NavigationAccessWorkflowTests
{
    [Fact]
    public async Task EmployeeNav_Anonymous_HidesWithoutLoadingRoles()
    {
        EmployeeNavViewComponent component = new(null!, null!, null!, null!)
        {
            ViewComponentContext = Context(new ClaimsPrincipal(new ClaimsIdentity())),
        };
        Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(await component.InvokeAsync()).Content);
    }

    [Fact]
    public async Task SecretaryNav_InvalidIdentity_HidesWithoutQuery()
    {
        SecretaryNavViewComponent component = new(null!, null!, null!, new AdminPreviewService(Options.Create(new FeatureFlagsOptions())))
        {
            ViewComponentContext = Context(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "invalid")], "test"))),
        };
        Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(await component.InvokeAsync()).Content);
    }

    [Fact]
    public async Task ImpersonationDepartment_Employee_HidesWithoutDatabase()
    {
        ImpersonationDepartmentViewComponent component = new(null!, null!, Options.Create(new FeatureFlagsOptions { MultiTenant = true }))
        {
            ViewComponentContext = Context(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, RoleNames.Employee)], "test"))),
        };
        Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(await component.InvokeAsync()).Content);
    }

    private static ViewComponentContext Context(ClaimsPrincipal user) =>
        new() { ViewContext = new ViewContext { HttpContext = new DefaultHttpContext { User = user } } };
}
