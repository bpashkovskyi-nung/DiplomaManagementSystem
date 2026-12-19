using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class SupervisorReadAccessTests
{
    [Fact]
    public async Task Details_InaccessibleDiploma_ReturnsNotFoundWithoutLoadingTimeline()
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        ISupervisorDiplomaDetailsService reader = DispatchProxy.Create<ISupervisorDiplomaDetailsService, DetailsProxy>();
        DetailsProxy proxy = (DetailsProxy)(object)reader;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        SupervisorController controller = new(null!, null!, reader, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!)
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

        Assert.IsType<NotFoundResult>(await controller.Details(diploma, CancellationToken.None));
        Assert.True(proxy.Called);
    }

    public class DetailsProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(ISupervisorDiplomaDetailsService.GetDetailsAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Equal(Diploma, args[1]);
            Called = true;
            return Task.FromResult<DiplomaDetailsDto?>(null);
        }
    }
}
