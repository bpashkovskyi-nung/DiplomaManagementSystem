using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Filters;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace DiplomaManagementSystem.Web.Tests.AdminPreview;

public sealed class AdminPreviewImpersonationFilterTests
{
    [Theory]
    [InlineData("Employee", true, false, true)]
    [InlineData("Student", false, true, true)]
    [InlineData("Employee", false, true, false)]
    [InlineData("Student", true, false, false)]
    [InlineData("Admin", true, true, false)]
    [InlineData("SuperAdmin", true, true, false)]
    public async Task Execute_Impersonating_RequiresActualAreaRole(string area, bool employee, bool student, bool allowed)
    {
        var http = new DefaultHttpContext();
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) };
        if (employee)
        {
            claims.Add(new(ClaimTypes.Role, RoleNames.Employee));
        }
        if (student)
        {
            claims.Add(new(ClaimTypes.Role, RoleNames.Student));
        }
        http.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var route = new RouteData();
        route.Values["area"] = area;
        var action = new ActionContext(http, route, new ActionDescriptor());
        var context = new ActionExecutingContext(action, [], new Dictionary<string, object?>(), new object());
        bool executed = false;
        var filter = new AdminPreviewImpersonationFilter(new Preview(), new Secretary(false));
        await filter.OnActionExecutionAsync(context, () =>
        {
            executed = true;
            return Task.FromResult(new ActionExecutedContext(action, [], new object()));
        });
        Assert.Equal(allowed, executed);
        if (!allowed)
        {
            Assert.IsType<RedirectToActionResult>(context.Result);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Execute_SecretaryArea_RequiresSecretaryAccess(bool allowed)
    {
        var http = new DefaultHttpContext();
        var id = Guid.NewGuid();
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "test"));
        var route = new RouteData();
        route.Values["area"] = "Secretary";
        var action = new ActionContext(http, route, new ActionDescriptor());
        var context = new ActionExecutingContext(action, [], new Dictionary<string, object?>(), new object());
        var access = new Secretary(allowed);
        bool executed = false;
        await new AdminPreviewImpersonationFilter(new Preview(), access).OnActionExecutionAsync(context, () =>
        {
            executed = true;
            return Task.FromResult(new ActionExecutedContext(action, [], new object()));
        });
        Assert.Equal(id, access.CheckedId);
        Assert.Equal(allowed, executed);
    }

    private sealed class Preview : IAdminPreviewService
    {
        public AdminPreviewMode GetMode(HttpContext context, ClaimsPrincipal? user = null) => AdminPreviewMode.Employee;
        public void SetMode(HttpContext context, AdminPreviewMode mode) => throw new NotSupportedException();
        public Guid? GetImpersonatedUserId(HttpContext context, ClaimsPrincipal? user = null) => Guid.Empty;
        public void SetImpersonatedUserId(HttpContext context, Guid id) => throw new NotSupportedException();
        public void ClearImpersonation(HttpContext context) => throw new NotSupportedException();
        public bool RequiresImpersonation(AdminPreviewMode mode) => true;
        public bool HasImpersonation(HttpContext context, ClaimsPrincipal? user = null) => true;
        public bool IsAdmin(ClaimsPrincipal user, HttpContext? context = null) => true;
        public bool IsActivePreview(HttpContext context) => true;
        public string GetModeDisplayName(AdminPreviewMode mode) => mode.ToString();
    }

    private sealed class Secretary(bool allowed) : ISecretaryAccessService
    {
        public Guid? CheckedId { get; private set; }
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            CheckedId = userId;
            return Task.FromResult(allowed);
        }
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
