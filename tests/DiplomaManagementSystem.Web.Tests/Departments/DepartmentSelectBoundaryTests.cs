using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class DepartmentSelectBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SelectPost_RequiresAdminAccessBeforeSettingDepartment(bool allowed)
    {
        IDepartmentContextService service = DispatchProxy.Create<IDepartmentContextService, DepartmentProxy>();
        DepartmentProxy state = (DepartmentProxy)(object)service;
        state.Allowed = allowed;
        Guid actor = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        state.Actor = actor;
        state.Department = department;
        DepartmentController controller = new(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test"))
                }
            }
        };

        IActionResult result = await controller.Select(department, CancellationToken.None);

        Assert.Equal(allowed, state.Selected);
        if (allowed)
        {
            Assert.Equal("Home", Assert.IsType<RedirectToActionResult>(result).ControllerName);
        }
        else
        {
            Assert.IsType<ForbidResult>(result);
        }
    }

    public class DepartmentProxy : DispatchProxy
    {
        public bool Allowed { get; set; }

        public Guid Actor { get; set; }

        public Guid Department { get; set; }

        public bool Selected { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == nameof(IDepartmentContextService.CanAccessAdminArea))
            {
                return Allowed;
            }

            if (method.Name == nameof(IDepartmentContextService.SetAdminDepartmentAsync))
            {
                Assert.True(Allowed);
                Assert.Equal(Actor, args![1]);
                Assert.Equal(Department, args[2]);
                Selected = true;
                return Task.CompletedTask;
            }

            throw new NotSupportedException(method.Name);
        }
    }
}
