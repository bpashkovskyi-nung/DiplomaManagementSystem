using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.AdminPreview;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.AdminPreview;

public sealed class AdminPreviewModeRulesTests
{
    private readonly AdminPreviewService _service =
        new(Options.Create(new FeatureFlagsOptions { MultiTenant = true }));

    [Theory]
    [InlineData(AdminPreviewMode.Secretary, "Secretary", true)]
    [InlineData(AdminPreviewMode.Secretary, "SuperAdmin", false)]
    [InlineData(AdminPreviewMode.Secretary, "Admin", false)]
    [InlineData(AdminPreviewMode.Secretary, "Employee", false)]
    [InlineData(AdminPreviewMode.Employee, "Employee", true)]
    [InlineData(AdminPreviewMode.Employee, "Secretary", false)]
    [InlineData(AdminPreviewMode.SuperAdmin, "SuperAdmin", true)]
    [InlineData(AdminPreviewMode.SuperAdmin, "Admin", false)]
    [InlineData(AdminPreviewMode.Admin, "Admin", true)]
    [InlineData(AdminPreviewMode.Admin, "SuperAdmin", false)]
    [InlineData(AdminPreviewMode.Student, "Student", true)]
    [InlineData(AdminPreviewMode.Student, "Employee", false)]
    public void CanShowAreaNav_ForSuperAdmin_ShowsOnlyCurrentModeArea(
        AdminPreviewMode mode,
        string area,
        bool expected)
    {
        DefaultHttpContext httpContext = CreateSuperAdminContext();
        _service.SetMode(httpContext, mode);

        bool canShow = AdminPreviewModeRules.CanShowAreaNav(
            _service,
            httpContext,
            httpContext.User,
            area);

        Assert.Equal(expected, canShow);
    }

    [Fact]
    public void CanShowAreaNav_ForRegularUser_AlwaysTrue()
    {
        DefaultHttpContext httpContext = new();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, RoleNames.Employee)],
            authenticationType: "test"));
        httpContext.Session = new TestSession();

        bool canShow = AdminPreviewModeRules.CanShowAreaNav(
            _service,
            httpContext,
            httpContext.User,
            "Employee");

        Assert.True(canShow);
    }

    private static DefaultHttpContext CreateSuperAdminContext()
    {
        DefaultHttpContext httpContext = new();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, RoleNames.SuperAdmin)],
            authenticationType: "test"));
        httpContext.Session = new TestSession();
        return httpContext;
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _store = new();

        public bool IsAvailable => true;

        public string Id { get; } = Guid.NewGuid().ToString();

        public IEnumerable<string> Keys => _store.Keys;

        public void Clear() => _store.Clear();

        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Remove(string key) => _store.Remove(key);

        public void Set(string key, byte[] value) => _store[key] = value;

        public bool TryGetValue(string key, out byte[] value) => _store.TryGetValue(key, out value!);
    }
}
