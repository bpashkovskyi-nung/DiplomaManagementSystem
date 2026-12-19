using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Web.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;

namespace DiplomaManagementSystem.Web.Tests;

public sealed class AccountRedirectWorkflowTests
{
    [Theory]
    [InlineData("/Employee/Diplomas", false, true)]
    [InlineData("//example.invalid", false, false)]
    [InlineData("https://example.invalid", true, false)]
    [InlineData(null, true, false)]
    public void Login_AuthenticatedUser_RejectsExternalRedirects(string? returnUrl, bool admin, bool local)
    {
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Role, admin ? RoleNames.Admin : RoleNames.Employee)], "test")),
        };
        AccountController controller = new(null!) { ControllerContext = new ControllerContext { HttpContext = http } };
        controller.Url = new UrlHelper(new ActionContext(http, new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()));

        IActionResult result = controller.Login(returnUrl);
        if (local)
        {
            Assert.Equal(returnUrl, Assert.IsType<RedirectResult>(result).Url);
        }
        else
        {
            RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Home", redirect.ControllerName);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal(admin ? "Admin" : null, redirect.RouteValues?["area"]);
        }
    }
}
