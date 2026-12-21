using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.AdminPreview;

public sealed class WorkRoleNavigationTests
{
    [Theory]
    [InlineData(AdminPreviewMode.Student, true, true, false, "Student")]
    [InlineData(AdminPreviewMode.Employee, true, true, false, "Employee")]
    [InlineData(AdminPreviewMode.Secretary, true, true, true, "Secretary")]
    [InlineData(AdminPreviewMode.Secretary, true, true, false, null)]
    [InlineData(AdminPreviewMode.Student, false, true, false, null)]
    [InlineData(AdminPreviewMode.Employee, true, false, true, null)]
    [InlineData(AdminPreviewMode.Admin, true, true, true, null)]
    public async Task OpenWorkRole_UsesActualRolesAndSecretaryAccess(
        AdminPreviewMode mode, bool student, bool employee, bool secretary, string? expectedArea)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())];
        if (student)
        {
            claims.Add(new Claim(ClaimTypes.Role, RoleNames.Student));
        }
        if (employee)
        {
            claims.Add(new Claim(ClaimTypes.Role, RoleNames.Employee));
        }
        DefaultHttpContext http = new() { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) };
        AdminPreviewController controller = new(
            new AdminPreviewService(Options.Create(new FeatureFlagsOptions())), null!, null!,
            new SecretaryAccess(secretary), null!, null!, null!, null!, Options.Create(new FeatureFlagsOptions()))
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };

        IActionResult result = await controller.OpenWorkRole(mode, CancellationToken.None);

        if (expectedArea is null)
        {
            Assert.IsType<ForbidResult>(result);
        }
        else
        {
            RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal(expectedArea, redirect.RouteValues!["area"]);
            Assert.Equal("Index", redirect.ActionName);
        }
        Assert.Same(http.User, controller.User);
    }

    [Fact]
    public void OpenWorkRole_RequiresAntiforgeryToken()
    {
        System.Reflection.MethodInfo method = typeof(AdminPreviewController).GetMethod(nameof(AdminPreviewController.OpenWorkRole))!;
        Assert.True(Attribute.IsDefined(method, typeof(ValidateAntiForgeryTokenAttribute)));
        Assert.True(Attribute.IsDefined(method, typeof(HttpPostAttribute)));
    }

    private sealed class SecretaryAccess(bool allowed) : ISecretaryAccessService
    {
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(allowed);
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
