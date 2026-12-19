using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class EmployeeSessionAccessTests
{
    [Fact]
    public async Task Index_UnknownSession_ReturnsNotFoundBeforeLoadingDiplomas()
    {
        Guid actor = Guid.NewGuid();
        Guid otherSession = Guid.NewGuid();
        IDepartmentProgressReportService reports = DispatchProxy.Create<IDepartmentProgressReportService, SessionsProxy>();
        SessionsProxy proxy = (SessionsProxy)(object)reports;
        proxy.Actor = actor;
        DiplomasController controller = new(null!, reports, null!, null!)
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

        IActionResult result = await controller.Index(otherSession, null, null, null, null, null, null,
            null, null, null, null, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
        Assert.True(proxy.Called);
    }

    public class SessionsProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal("ListDepartmentSessionsAsync", method!.Name);
            Assert.Equal(Actor, args![0]);
            Called = true;
            return Task.FromResult<IReadOnlyList<(Guid SessionId, string Label)>>([]);
        }
    }
}
