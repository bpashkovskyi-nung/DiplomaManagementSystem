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

public sealed class HomeModulesBoundaryTests
{
    [Fact]
    public async Task Modules_EmployeeSecretary_ListsBothRolesWithoutPreviewModes()
    {
        Guid actor = Guid.NewGuid();
        ISecretaryAccessService access = DispatchProxy.Create<ISecretaryAccessService, SecretaryProxy>();
        ((SecretaryProxy)(object)access).Actor = actor;
        FeatureFlagsOptions flags = new() { MultiTenant = true };
        HomeController controller = new(access, new AdminPreviewService(Options.Create(flags)), Options.Create(flags))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, actor.ToString()), new Claim(ClaimTypes.Role, RoleNames.Employee)], "test"))
                }
            }
        };

        ViewResult result = Assert.IsType<ViewResult>(await controller.Modules(CancellationToken.None));
        var cards = Assert.IsAssignableFrom<IEnumerable<DiplomaManagementSystem.Web.Models.ModuleCardViewModel>>(result.Model).ToList();

        Assert.Equal(new[] { "Secretary", "Employee" }, cards.Select(card => card.Area));
        Assert.All(cards, card => Assert.Null(card.PreviewMode));
    }

    public class SecretaryProxy : DispatchProxy
    {
        public Guid Actor { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(ISecretaryAccessService.IsSecretaryAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            return Task.FromResult(true);
        }
    }
}
