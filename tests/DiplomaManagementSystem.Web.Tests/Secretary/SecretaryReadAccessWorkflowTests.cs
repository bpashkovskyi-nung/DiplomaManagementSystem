using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.Areas.Secretary.Controllers;
using DiplomaManagementSystem.Web.Secretary;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class SecretaryReadAccessWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Details_SessionAccess_StopsBeforeReadingWhenDenied(bool allowed)
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        ISecretarySessionService sessions = DispatchProxy.Create<ISecretarySessionService, ReadProxy>();
        ISecretaryAccessService access = DispatchProxy.Create<ISecretaryAccessService, ReadProxy>();
        ISecretaryDiplomaDetailsService details = DispatchProxy.Create<ISecretaryDiplomaDetailsService, ReadProxy>();
        foreach (ReadProxy proxy in new[] { (ReadProxy)(object)sessions, (ReadProxy)(object)access, (ReadProxy)(object)details })
        {
            proxy.Actor = actor;
            proxy.Session = session;
            proxy.Diploma = diploma;
            proxy.Allowed = allowed;
        }
        DiplomasController controller = new(sessions, access, null!, details, null!, null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
                },
            },
        };

        IActionResult result = await controller.Details(diploma, CancellationToken.None);
        Assert.Equal(allowed, ((ReadProxy)(object)details).Called);
        if (allowed)
        {
            Assert.IsType<NotFoundResult>(result);
        }
        else
        {
            RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Select", redirect.ActionName);
            Assert.Equal("Session", redirect.ControllerName);
        }
    }

    public class ReadProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Session { get; set; }
        public Guid Diploma { get; set; }
        public bool Allowed { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Called = true;
            switch (method!.Name)
            {
                case nameof(ISecretarySessionService.GetSelectedSessionId):
                    return (Guid?)Session;
                case nameof(ISecretaryAccessService.CanAccessSessionAsync):
                    Assert.Equal(Actor, args![0]);
                    Assert.Equal(Session, args[1]);
                    return Task.FromResult(Allowed);
                case nameof(ISecretaryDiplomaDetailsService.GetDetailsAsync):
                    Assert.True(Allowed);
                    Assert.Equal(Session, args![0]);
                    Assert.Equal(Diploma, args[1]);
                    return Task.FromResult<DiplomaDetailsDto?>(null);
                default:
                    throw new NotSupportedException(method.Name);
            }
        }
    }
}
