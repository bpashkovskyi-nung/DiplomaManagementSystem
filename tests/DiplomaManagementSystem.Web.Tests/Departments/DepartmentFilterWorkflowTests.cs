using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class DepartmentFilterWorkflowTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public async Task Execute_IdentityAndContext_ControlsActionExecution(bool employee, bool validId, bool redirect)
    {
        Guid id = Guid.NewGuid();
        IDepartmentContextService service = DispatchProxy.Create<IDepartmentContextService, ContextProxy>();
        ContextProxy proxy = (ContextProxy)(object)service;
        proxy.Id = id;
        proxy.Employee = employee;
        proxy.Redirect = redirect;
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, validId ? id.ToString() : "invalid")], "test")),
        };
        ActionContext action = new(http, new RouteData(), new ActionDescriptor());
        ActionExecutingContext context = new(action, [], new Dictionary<string, object?>(), new object());
        bool executed = false;
        Task<ActionExecutedContext> Next()
        {
            executed = true;
            return Task.FromResult(new ActionExecutedContext(action, [], new object()));
        }
        if (employee)
        {
            await new EmployeeDepartmentContextFilter(service).OnActionExecutionAsync(context, Next);
        }
        else
        {
            await new AdminDepartmentContextFilter(service).OnActionExecutionAsync(context, Next);
        }

        Assert.Equal(validId && !redirect, executed);
        Assert.Equal(validId, proxy.Called);
        if (!validId)
        {
            Assert.IsType<ChallengeResult>(context.Result);
        }
        else if (redirect)
        {
            Assert.IsType<ForbidResult>(context.Result);
        }
    }

    public class ContextProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Employee { get; set; }
        public bool Redirect { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Employee ? nameof(IDepartmentContextService.EnsureEmployeeContextAsync)
                : nameof(IDepartmentContextService.EnsureAdminContextAsync), method!.Name);
            Assert.Equal(Id, args![1]);
            Called = true;
            return Task.FromResult<IActionResult?>(Redirect ? new ForbidResult() : null);
        }
    }
}
