using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests;

public sealed class HomeControllerTests
{
    [Theory]
    [InlineData(true, "SuperAdmin")]
    [InlineData(false, "Admin")]
    public async Task Index_SuperAdminWithoutSelectedMode_RedirectsToAvailableHome(bool multiTenant, string area)
    {
        DefaultHttpContext context = SuperAdminContext();
        var flags = Options.Create(new FeatureFlagsOptions { MultiTenant = multiTenant });
        HomeController controller = new(new FakeSecretaryAccessService(), new AdminPreviewService(flags), flags)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Index(CancellationToken.None));

        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Home", result.ControllerName);
        Assert.Equal(area, result.RouteValues!["area"]);
    }

    [Fact]
    public async Task Modules_SuperAdminWithoutSelectedMode_RedirectsToSuperAdminHome()
    {
        DefaultHttpContext context = SuperAdminContext();
        var flags = Options.Create(new FeatureFlagsOptions { MultiTenant = true });
        HomeController controller = new(new FakeSecretaryAccessService(), new AdminPreviewService(flags), flags)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Modules(CancellationToken.None));

        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Home", result.ControllerName);
        Assert.Equal("SuperAdmin", result.RouteValues!["area"]);
    }

    [Fact]
    public async Task Index_AnonymousUser_ReturnsLandingView()
    {
        HomeController controller = CreateController(new(), new AdminPreviewService(Options.Create(new FeatureFlagsOptions())));

        Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None));
    }

    [Fact]
    public async Task Index_SecretaryRole_RedirectsToSecretaryArea()
    {
        Guid userId = Guid.NewGuid();
        HomeController controller = CreateController(new() { SecretaryId = userId }, new AdminPreviewService(Options.Create(new FeatureFlagsOptions())),
            User((ClaimTypes.NameIdentifier, userId.ToString()), (ClaimTypes.Role, RoleNames.Employee)));

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Index(CancellationToken.None));

        Assert.Equal("Diplomas", result.ControllerName);
        Assert.Equal("Secretary", result.RouteValues!["area"]);
    }

    [Fact]
    public async Task Index_StudentRole_RedirectsToDiploma()
    {
        HomeController controller = CreateController(new(), new AdminPreviewService(Options.Create(new FeatureFlagsOptions())),
            User((ClaimTypes.Role, RoleNames.Student)));

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Index(CancellationToken.None));

        Assert.Equal("Diploma", result.ControllerName);
        Assert.Equal("Student", result.RouteValues!["area"]);
    }

    [Fact]
    public async Task Index_EmployeeRole_RedirectsToDepartmentDiplomas()
    {
        HomeController controller = CreateController(new(), new AdminPreviewService(Options.Create(new FeatureFlagsOptions())),
            User((ClaimTypes.Role, RoleNames.Employee)));

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Index(CancellationToken.None));

        Assert.Equal("Diplomas", result.ControllerName);
        Assert.Equal("Employee", result.RouteValues!["area"]);
    }

    [Theory]
    [InlineData(AdminPreviewMode.Admin, "Admin")]
    [InlineData(AdminPreviewMode.Employee, "Employee")]
    [InlineData(AdminPreviewMode.Student, "Student")]
    [InlineData(AdminPreviewMode.Secretary, "Secretary")]
    public async Task Index_AdminPreviewRoutesToSelectedArea(AdminPreviewMode mode, string area)
    {
        DefaultHttpContext context = SuperAdminContext();
        AdminPreviewService preview = new(Options.Create(new FeatureFlagsOptions { MultiTenant = true }));
        preview.SetMode(context, mode);
        if (preview.RequiresImpersonation(mode))
        {
            preview.SetImpersonatedUserId(context, Guid.NewGuid());
        }

        HomeController controller = CreateController(new(), preview, context.User, context);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Index(CancellationToken.None));

        Assert.Equal(area, result.RouteValues!["area"]);
    }

    [Fact]
    public async Task Index_AdminPreviewWithoutRequiredImpersonationRedirectsToPicker()
    {
        DefaultHttpContext context = SuperAdminContext();
        AdminPreviewService preview = new(Options.Create(new FeatureFlagsOptions { MultiTenant = true }));
        preview.SetMode(context, AdminPreviewMode.Student);
        HomeController controller = CreateController(new(), preview, context.User, context);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Index(CancellationToken.None));

        Assert.Equal("SelectUser", result.ActionName);
        Assert.Equal("AdminPreview", result.ControllerName);
        Assert.Equal(AdminPreviewMode.Student, result.RouteValues!["mode"]);
    }

    private static HomeController CreateController(
        FakeSecretaryAccessService secretary,
        IAdminPreviewService preview,
        ClaimsPrincipal? user = null,
        DefaultHttpContext? context = null) =>
        new(secretary, preview, Options.Create(new FeatureFlagsOptions { MultiTenant = true }))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = context ?? new DefaultHttpContext { User = user ?? new ClaimsPrincipal(new ClaimsIdentity()) },
            },
        };

    private static ClaimsPrincipal User(params (string Type, string Value)[] claims) => new(new ClaimsIdentity(
        claims.Select(claim => new Claim(claim.Type, claim.Value)), "test"));

    private static DefaultHttpContext SuperAdminContext()
    {
        DefaultHttpContext context = new() { User = User((ClaimTypes.Role, RoleNames.SuperAdmin)) };
        context.Session = new TestSession();
        return context;
    }

    private sealed class FakeSecretaryAccessService : ISecretaryAccessService
    {
        public Guid? SecretaryId { get; init; }
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(SecretaryId == userId);
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SecretarySessionOptionDto>>([]);
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _values = [];
        public bool IsAvailable => true;
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public IEnumerable<string> Keys => _values.Keys;
        public void Clear() => _values.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _values.Remove(key);
        public void Set(string key, byte[] value) => _values[key] = value;
        public bool TryGetValue(string key, out byte[] value) => _values.TryGetValue(key, out value!);
    }
}
