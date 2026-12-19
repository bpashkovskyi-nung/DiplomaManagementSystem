using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests;

public sealed class HomeRoleRoutingWorkflowTests
{
    [Theory]
    [InlineData(RoleNames.Student, false, "Student", "Diploma")]
    [InlineData(RoleNames.Employee, false, "Employee", "Diplomas")]
    [InlineData(RoleNames.Employee, true, "Secretary", "Diplomas")]
    public async Task Index_AuthenticatedRoles_RoutesToAppropriateCabinet(string role, bool secretary, string area, string controllerName)
    {
        Guid id = Guid.NewGuid();
        ISecretaryAccessService access = DispatchProxy.Create<ISecretaryAccessService, AccessProxy>();
        AccessProxy proxy = (AccessProxy)(object)access;
        proxy.Id = id;
        proxy.Secretary = secretary;
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Role, role)], "test")),
        };
        var flags = Options.Create(new FeatureFlagsOptions());
        HomeController controller = new(access, new AdminPreviewService(flags), flags)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Index(CancellationToken.None));
        Assert.Equal("Index", result.ActionName);
        Assert.Equal(controllerName, result.ControllerName);
        Assert.Equal(area, result.RouteValues!["area"]);
        Assert.True(proxy.Called);
    }

    public class AccessProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Secretary { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(ISecretaryAccessService.IsSecretaryAsync), method!.Name);
            Assert.Equal(Id, args![0]);
            Called = true;
            return Task.FromResult(Secretary);
        }
    }
}
