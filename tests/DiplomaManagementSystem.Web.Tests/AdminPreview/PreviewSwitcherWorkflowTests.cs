using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Models;
using DiplomaManagementSystem.Web.ViewComponents;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.AdminPreview;

public sealed class PreviewSwitcherWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invoke_SuperAdmin_MapsModesAndSelection(bool multiTenant)
    {
        var flags = Options.Create(new FeatureFlagsOptions { MultiTenant = multiTenant });
        AdminPreviewService service = new(flags);
        DefaultHttpContext http = new()
        {
            Session = new MemorySession(),
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Role, RoleNames.SuperAdmin), new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "test")),
        };
        service.SetMode(http, AdminPreviewMode.Student);
        AdminPreviewViewComponent component = new(service, null!, null!, null!, flags)
        {
            ViewComponentContext = new ViewComponentContext { ViewContext = new ViewContext { HttpContext = http } },
        };

        ViewViewComponentResult result = Assert.IsType<ViewViewComponentResult>(await component.InvokeAsync("banner"));
        AdminPreviewViewModel model = Assert.IsType<AdminPreviewViewModel>(result.ViewData!.Model);
        Assert.Equal("Banner", result.ViewName);
        Assert.Equal(multiTenant, model.MultiTenantEnabled);
        Assert.Equal(multiTenant ? 5 : 4, model.Options.Count);
        Assert.Equal(AdminPreviewMode.Student, Assert.Single(model.Options.Where(option => option.IsSelected)).Mode);
        Assert.True(model.RequiresUserSelection);
        Assert.True(model.IsActivePreview);
        Assert.False(model.NeedsDepartmentSelection);
    }

    private sealed class MemorySession : ISession
    {
        private readonly Dictionary<string, byte[]> _values = [];
        public bool IsAvailable => true;
        public string Id => "test";
        public IEnumerable<string> Keys => _values.Keys;
        public void Clear() => _values.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _values.Remove(key);
        public void Set(string key, byte[] value) => _values[key] = value;
        public bool TryGetValue(string key, out byte[] value) => _values.TryGetValue(key, out value!);
    }
}
