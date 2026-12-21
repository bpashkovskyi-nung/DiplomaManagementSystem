using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.ViewComponents;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.AdminPreview;

public sealed class AdminPreviewComponentAccessTests
{
    [Theory]
    [InlineData("banner")]
    [InlineData("switcher")]
    public async Task Invoke_NonAdmin_HidesPreviewWithoutLookingUpUsers(string part)
    {
        IAdminPreviewService preview = DispatchProxy.Create<IAdminPreviewService, DeniedProxy>();
        AdminPreviewViewComponent component = new(preview, null!, null!, null!, Options.Create(new FeatureFlagsOptions()))
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "test")], "test")),
                    },
                },
            },
        };

        Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(await component.InvokeAsync(part)).Content);
    }

    public class DeniedProxy : DispatchProxy
    {
        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IAdminPreviewService.IsAdmin), method!.Name);
            return false;
        }
    }
}
