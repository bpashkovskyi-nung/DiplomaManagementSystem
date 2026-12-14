using System.Security.Claims;

using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class EmployeeDepartmentControllerTests
{
    [Fact]
    public async Task Select_WhenNoDepartments_ReturnsEmptyViewModel()
    {
        Guid userId = Guid.NewGuid();
        FakeDepartmentContextService service = new();

        ViewResult result = Assert.IsType<ViewResult>(await CreateController(service, userId).Select(CancellationToken.None));

        Assert.Equal(userId, service.LastUserId);

        Assert.Empty(Assert.IsType<DepartmentSelectViewModel>(result.Model).Departments);
    }

    [Fact]
    public async Task Select_WhenOnlyOneDepartment_SetsItAndRedirectsHome()
    {
        Guid userId = Guid.NewGuid();
        Guid departmentId = Guid.NewGuid();
        FakeDepartmentContextService service = new()
        {
            Options = [new(departmentId, "Факультет — кафедра")],
        };
        DepartmentController controller = CreateController(service, userId);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Select(CancellationToken.None));

        Assert.Equal("Home", result.ControllerName);
        Assert.Equal(userId, service.LastUserId);
        Assert.Equal(departmentId, service.LastDepartmentId);
    }

    [Fact]
    public async Task Select_WhenSeveralDepartments_ShowsChoices()
    {
        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        FakeDepartmentContextService service = new()
        {
            Options = [new(firstId, "Кафедра A"), new(secondId, "Кафедра B")],
        };

        ViewResult result = Assert.IsType<ViewResult>(await CreateController(service, userId).Select(CancellationToken.None));
        DepartmentSelectViewModel model = Assert.IsType<DepartmentSelectViewModel>(result.Model);

        Assert.Equal(userId, service.LastUserId);
        Assert.Collection(model.Departments,
            first => { Assert.Equal("Кафедра A", first.Text); Assert.Equal(firstId.ToString(), first.Value); },
            second => { Assert.Equal("Кафедра B", second.Text); Assert.Equal(secondId.ToString(), second.Value); });
    }

    [Fact]
    public async Task SelectPost_SetsRequestedDepartmentAndRedirectsHome()
    {
        Guid userId = Guid.NewGuid();
        Guid departmentId = Guid.NewGuid();
        FakeDepartmentContextService service = new();

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await CreateController(service, userId).Select(departmentId, CancellationToken.None));

        Assert.Equal("Home", result.ControllerName);
        Assert.Equal(userId, service.LastUserId);
        Assert.Equal(departmentId, service.LastDepartmentId);
    }

    [Fact]
    public async Task Select_WithoutUserIdClaimThrows()
    {
        DepartmentController controller = CreateController(new(), null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => controller.Select(CancellationToken.None));
    }

    private static DepartmentController CreateController(FakeDepartmentContextService service, Guid? userId = null)
    {
        ClaimsIdentity identity = userId is Guid id
            ? new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "test")
            : new ClaimsIdentity();
        return new DepartmentController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) },
            },
        };
    }

    private sealed class FakeDepartmentContextService : IDepartmentContextService
    {
        public IReadOnlyList<DepartmentSelectOption> Options { get; init; } = [];
        public Guid? LastUserId { get; private set; }
        public Guid? LastDepartmentId { get; private set; }
        public bool CanAccessAdminArea(ClaimsPrincipal user) => false;
        public Task<IReadOnlyList<DepartmentSelectOption>> GetAdminSelectOptionsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DepartmentSelectOption>>([]);
        public Task<IReadOnlyList<DepartmentSelectOption>> GetEmployeeSelectOptionsAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            LastUserId = userId;
            return Task.FromResult(Options);
        }
        public Task<IActionResult?> EnsureAdminContextAsync(HttpContext httpContext, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IActionResult?>(null);
        public Task<IActionResult?> EnsureEmployeeContextAsync(HttpContext httpContext, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IActionResult?>(null);
        public Task SetAdminDepartmentAsync(HttpContext httpContext, Guid userId, Guid departmentId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task SetEmployeeDepartmentAsync(HttpContext httpContext, Guid userId, Guid departmentId, CancellationToken cancellationToken = default)
        {
            LastUserId = userId;
            LastDepartmentId = departmentId;
            return Task.CompletedTask;
        }
    }
}
