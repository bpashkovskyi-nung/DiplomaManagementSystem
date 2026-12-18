using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.Areas.Secretary.Controllers;
using DiplomaManagementSystem.Web.Areas.Secretary.Models;
using DiplomaManagementSystem.Web.Secretary;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class DiplomasSessionBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Admit_WithoutAccessibleSession_RedirectsBeforeAction(bool selected)
    {
        DiplomasController controller = new(new Session(selected ? Guid.NewGuid() : null), new DeniedAccess(),
            null!, null!, null!, null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "test")),
                },
            },
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Admit(new AdmitDiplomaViewModel { DiplomaId = Guid.NewGuid() }, CancellationToken.None));
        Assert.Equal("Select", result.ActionName);
        Assert.Equal("Session", result.ControllerName);
    }

    private sealed class Session(Guid? id) : ISecretarySessionService
    {
        public Guid? GetSelectedSessionId(HttpContext httpContext) => id;
        public Task SetSelectedSessionAsync(HttpContext httpContext, Guid userId, Guid defenceSessionId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class DeniedAccess : ISecretaryAccessService
    {
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId,
            CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SecretarySessionOptionDto>>([]);
    }
}
