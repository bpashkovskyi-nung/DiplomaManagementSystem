using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.ViewComponents;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;

namespace DiplomaManagementSystem.Web.Tests.AdminPreview;

public sealed class SecretaryNavigationAccessTests
{
    [Fact]
    public async Task Invoke_Unauthenticated_HidesNavigationWithoutAccessLookup()
    {
        SecretaryNavViewComponent component = CreateComponent(new ClaimsPrincipal(new ClaimsIdentity()), null!, null!);
        Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(await component.InvokeAsync()).Content);
    }

    [Fact]
    public async Task Invoke_InvalidUserId_HidesNavigationWithoutAccessLookup()
    {
        ClaimsPrincipal user = new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "invalid")], "test"));
        SecretaryNavViewComponent component = CreateComponent(user, null!, new NonAdminPreview());
        Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(await component.InvokeAsync()).Content);
    }

    [Fact]
    public async Task Invoke_EmployeeWithoutSecretaryAccess_HidesNavigation()
    {
        Guid id = Guid.NewGuid();
        ClaimsPrincipal user = new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "test"));
        DeniedSecretaryAccess access = new();
        SecretaryNavViewComponent component = CreateComponent(user, access, new NonAdminPreview());
        Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(await component.InvokeAsync()).Content);
        Assert.Equal(id, access.CheckedId);
    }

    private static SecretaryNavViewComponent CreateComponent(ClaimsPrincipal user, ISecretaryAccessService access, IAdminPreviewService preview) =>
        new(access, null!, null!, preview)
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext { HttpContext = new DefaultHttpContext { User = user } },
            },
        };

    private sealed class DeniedSecretaryAccess : ISecretaryAccessService
    {
        public Guid? CheckedId { get; private set; }
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            CheckedId = userId;
            return Task.FromResult(false);
        }
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class NonAdminPreview : IAdminPreviewService
    {
        public bool IsAdmin(ClaimsPrincipal user, HttpContext? context = null) => false;
        public AdminPreviewMode GetMode(HttpContext context, ClaimsPrincipal? user = null) => throw new NotSupportedException();
        public void SetMode(HttpContext context, AdminPreviewMode mode) => throw new NotSupportedException();
        public Guid? GetImpersonatedUserId(HttpContext context, ClaimsPrincipal? user = null) => throw new NotSupportedException();
        public void SetImpersonatedUserId(HttpContext context, Guid id) => throw new NotSupportedException();
        public void ClearImpersonation(HttpContext context) => throw new NotSupportedException();
        public bool RequiresImpersonation(AdminPreviewMode mode) => throw new NotSupportedException();
        public bool HasImpersonation(HttpContext context, ClaimsPrincipal? user = null) => throw new NotSupportedException();
        public bool IsActivePreview(HttpContext context) => throw new NotSupportedException();
        public string GetModeDisplayName(AdminPreviewMode mode) => throw new NotSupportedException();
    }
}
