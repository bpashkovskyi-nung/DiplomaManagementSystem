using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class SupervisorProgressPageBoundaryTests
{
    [Fact]
    public async Task Progress_SelectedSession_PassesActorAndSessionToService()
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        ISupervisorProgressService service = DispatchProxy.Create<ISupervisorProgressService, ProgressProxy>();
        ProgressProxy proxy = (ProgressProxy)(object)service;
        proxy.Actor = actor;
        proxy.Session = session;
        SupervisorController controller = new(null!, null!, null!, service, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test"))
                }
            }
        };

        SupervisorProgressPageDto page = Assert.IsType<SupervisorProgressPageDto>(
            Assert.IsType<ViewResult>(await controller.Progress(session, CancellationToken.None)).Model);
        Assert.Equal(session, page.SessionId);
    }

    public class ProgressProxy : DispatchProxy
    {
        public Guid Actor { get; set; }

        public Guid Session { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(ISupervisorProgressService.GetPageAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Equal(Session, args[1]);
            return Task.FromResult(new SupervisorProgressPageDto(Session, "Session", [], []));
        }
    }
}
