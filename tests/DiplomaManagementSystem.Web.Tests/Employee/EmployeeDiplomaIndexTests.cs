using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class EmployeeDiplomaIndexTests
{
    [Fact]
    public async Task Index_NoSessions_RendersEmptySelectionWithoutListingDiplomas()
    {
        Guid actor = Guid.NewGuid();
        IDepartmentProgressReportService reports = DispatchProxy.Create<IDepartmentProgressReportService, SessionProxy>();
        ((SessionProxy)(object)reports).Actor = actor;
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

        ViewResult view = Assert.IsType<ViewResult>(await controller.Index(null, null, null, null, null, null,
            null, null, null, null, null, CancellationToken.None));
        EmployeeSessionDiplomasPageViewModel model = Assert.IsType<EmployeeSessionDiplomasPageViewModel>(view.Model);
        Assert.Null(model.SelectedSessionId);
        Assert.Empty(model.Sessions);
    }

    public class SessionProxy : DispatchProxy
    {
        public Guid Actor { get; set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDepartmentProgressReportService.ListDepartmentSessionsAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            return Task.FromResult<IReadOnlyList<(Guid SessionId, string Label)>>([]);
        }
    }
}
