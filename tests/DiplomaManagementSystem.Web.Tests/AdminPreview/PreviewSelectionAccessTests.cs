using System.Reflection;

using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.AdminPreview;

public sealed class PreviewSelectionAccessTests
{
    [Fact]
    public async Task SetUser_HomeMode_ReturnsHomeWithoutLookup()
    {
        IAdminPreviewService preview = DispatchProxy.Create<IAdminPreviewService, HomeProxy>();
        AdminPreviewController controller = new(preview, null!, null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SetUser(Guid.NewGuid()));
        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Home", result.ControllerName);
    }

    public class HomeProxy : DispatchProxy
    {
        protected override object Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            nameof(IAdminPreviewService.IsAdmin) => true,
            nameof(IAdminPreviewService.GetMode) => AdminPreviewMode.Admin,
            nameof(IAdminPreviewService.RequiresImpersonation) => false,
            _ => throw new NotSupportedException(method.Name),
        };
    }
}
