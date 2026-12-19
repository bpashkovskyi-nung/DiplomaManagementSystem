using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.Areas.Secretary.Models;
using DiplomaManagementSystem.Web.Areas.Secretary.ViewComponents;
using DiplomaManagementSystem.Web.Secretary;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class SessionSelectorWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invoke_AccessibleSessions_MapsSelectedOrHidesEmpty(bool available)
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        ISecretarySessionService sessions = DispatchProxy.Create<ISecretarySessionService, SelectorProxy>();
        ISecretaryAccessService access = DispatchProxy.Create<ISecretaryAccessService, SelectorProxy>();
        foreach (SelectorProxy proxy in new[] { (SelectorProxy)(object)sessions, (SelectorProxy)(object)access })
        {
            proxy.Actor = actor;
            proxy.Session = session;
            proxy.Available = available;
        }
        SessionSelectorViewComponent component = new(sessions, access)
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
                    },
                },
            },
        };

        IViewComponentResult result = await component.InvokeAsync();
        if (available)
        {
            SessionSelectorViewModel model = Assert.IsType<SessionSelectorViewModel>(Assert.IsType<ViewViewComponentResult>(result).ViewData!.Model);
            Assert.Equal(session, model.SelectedSessionId);
            Assert.True(Assert.Single(model.Sessions).Selected);
        }
        else
        {
            Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(result).Content);
        }
    }

    public class SelectorProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Session { get; set; }
        public bool Available { get; set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == nameof(ISecretarySessionService.GetSelectedSessionId))
            {
                return (Guid?)Session;
            }
            Assert.Equal(nameof(ISecretaryAccessService.GetAccessibleSessionsAsync), method.Name);
            Assert.Equal(Actor, args![0]);
            return Task.FromResult<IReadOnlyList<SecretarySessionOptionDto>>(Available ? [new(Session, "Session")] : []);
        }
    }
}
