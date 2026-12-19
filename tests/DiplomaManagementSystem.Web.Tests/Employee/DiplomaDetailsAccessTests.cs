using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class DiplomaDetailsAccessTests
{
    [Fact]
    public async Task Details_UnknownOrInaccessibleDiploma_ReturnsNotFoundForActor()
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDepartmentDiplomaReadService reader = DispatchProxy.Create<IDepartmentDiplomaReadService, ReadProxy>();
        ReadProxy proxy = (ReadProxy)(object)reader;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        DiplomasController controller = new(null!, null!, null!, reader)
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

    public class ReadProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDepartmentDiplomaReadService.GetTimelineAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Equal(Diploma, args[1]);
            Called = true;
            return Task.FromResult<DiplomaManagementSystem.Application.Employee.Dtos.DepartmentDiplomaTimelineDto?>(null);
        }
    }
}
