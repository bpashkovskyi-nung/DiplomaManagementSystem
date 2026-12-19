using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.Areas.Secretary.Controllers;
using DiplomaManagementSystem.Web.Secretary;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class SessionSelectionBoundaryTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Select_OnlyOneAccessibleSession_AutoSelects(int count)
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        ISecretarySessionService sessions = DispatchProxy.Create<ISecretarySessionService, SessionProxy>();
        ISecretaryAccessService access = DispatchProxy.Create<ISecretaryAccessService, SessionProxy>();
        SessionProxy state = (SessionProxy)(object)sessions;
        state.Session = session;
        state.Actor = actor;
        SessionProxy permissions = (SessionProxy)(object)access;
        permissions.Session = session;
        permissions.Actor = actor;
        permissions.Count = count;
        SessionController controller = new(sessions, access)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test"))
                }
            }
        };

        IActionResult result = await controller.Select(CancellationToken.None);

        Assert.Equal(count == 1, state.Selected);
        if (count == 1)
        {
            Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
        }
        else
        {
            Assert.IsType<ViewResult>(result);
        }
    }

    public class SessionProxy : DispatchProxy
    {
        public Guid Session { get; set; }

        public Guid Actor { get; set; }

        public int Count { get; set; }

        public bool Selected { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case nameof(ISecretaryAccessService.GetAccessibleSessionsAsync):
                    Assert.Equal(Actor, args![0]);
                    IReadOnlyList<SecretarySessionOptionDto> options = Enumerable.Range(0, Count)
                        .Select(index => new SecretarySessionOptionDto(index == 0 ? Session : Guid.NewGuid(), "Session"))
                        .ToList();
                    return Task.FromResult(options);
                case nameof(ISecretarySessionService.GetSelectedSessionId):
                    return null;
                case nameof(ISecretarySessionService.SetSelectedSessionAsync):
                    Assert.Equal(Actor, args![1]);
                    Assert.Equal(Session, args[2]);
                    Selected = true;
                    return Task.CompletedTask;
                default:
                    throw new NotSupportedException(method.Name);
            }
        }
    }
}
