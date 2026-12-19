using System.Security.Claims;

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

public sealed class PreviewSelectionFilterTests
{
    [Theory]
    [InlineData(false, true, "Employee", false)]
    [InlineData(true, false, "Employee", false)]
    [InlineData(true, true, "Other", false)]
    [InlineData(true, true, "Student", true)]
    public async Task Execute_WithoutSelectedUser_RedirectsOnlyForMatchingPreviewArea(
        bool admin, bool active, string area, bool redirects)
    {
        DefaultHttpContext http = new();
        http.Request.Path = "/Student/Diploma";
        http.Request.QueryString = new QueryString("?page=2");
        RouteData route = new();
        route.Values["area"] = area;
        ActionContext action = new(http, route, new ActionDescriptor());
        ActionExecutingContext context = new(action, [], new Dictionary<string, object?>(), new object());
        bool executed = false;
        PreviewSelectionFilterPreview preview = new(admin, active);
        await new AdminPreviewImpersonationFilter(preview, new NoSecretary()).OnActionExecutionAsync(context, () =>
        {
            executed = true;
            return Task.FromResult(new ActionExecutedContext(action, [], new object()));
        });

        Assert.Equal(!redirects, executed);
        if (redirects)
        {
            RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(context.Result);
            Assert.Equal("SelectUser", result.ActionName);
            Assert.Equal("AdminPreview", result.ControllerName);
            Assert.Equal(AdminPreviewMode.Student, result.RouteValues!["mode"]);
            Assert.Equal("/Student/Diploma?page=2", result.RouteValues["returnUrl"]);
        }
        else
        {
            Assert.Null(context.Result);
        }
    }

    [Theory]
    [InlineData("Admin", "Diploma", "Student")]
    [InlineData("Employee", "Home", "Student")]
    [InlineData("Secretary", "Diplomas", "Student")]
    public async Task Execute_WithoutSelectedUser_RejectsOtherProtectedAreas(string area, string controller, string expectedArea)
    {
        DefaultHttpContext http = new();
        RouteData route = new();
        route.Values["area"] = area;
        route.Values["controller"] = controller;
        ActionContext action = new(http, route, new ActionDescriptor());
        ActionExecutingContext context = new(action, [], new Dictionary<string, object?>(), new object());
        bool executed = false;
        await new AdminPreviewImpersonationFilter(new PreviewSelectionFilterPreview(true, true), new NoSecretary())
            .OnActionExecutionAsync(context, () =>
            {
                executed = true;
                return Task.FromResult(new ActionExecutedContext(action, [], new object()));
            });

        Assert.False(executed);
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(context.Result);
        Assert.Equal(expectedArea, result.RouteValues!["area"]);
        Assert.Equal("Diploma", result.ControllerName);
    }

    private sealed class PreviewSelectionFilterPreview(bool admin, bool active) : IAdminPreviewService
    {
        public AdminPreviewMode GetMode(HttpContext context, ClaimsPrincipal? user = null) => AdminPreviewMode.Student;
        public void SetMode(HttpContext context, AdminPreviewMode mode) => throw new NotSupportedException();
        public Guid? GetImpersonatedUserId(HttpContext context, ClaimsPrincipal? user = null) => null;
        public void SetImpersonatedUserId(HttpContext context, Guid id) => throw new NotSupportedException();
        public void ClearImpersonation(HttpContext context) => throw new NotSupportedException();
        public bool RequiresImpersonation(AdminPreviewMode mode) => true;
        public bool HasImpersonation(HttpContext context, ClaimsPrincipal? user = null) => false;
        public bool IsAdmin(ClaimsPrincipal user, HttpContext? context = null) => admin;
        public bool IsActivePreview(HttpContext context) => active;
        public string GetModeDisplayName(AdminPreviewMode mode) => mode.ToString();
    }

    private sealed class NoSecretary : ISecretaryAccessService
    {
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
