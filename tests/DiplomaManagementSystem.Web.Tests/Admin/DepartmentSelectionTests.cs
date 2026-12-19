using System.Security.Claims;

using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class DepartmentSelectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Select_WhenAccessDenied_ForbidsWithoutChangingDepartment(bool post)
    {
        ContextService service = new() { Allowed = false };
        DepartmentController controller = Create(service, Guid.NewGuid().ToString());

        IActionResult result = post
            ? await controller.Select(Guid.NewGuid(), CancellationToken.None)
            : await controller.Select(CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
        Assert.Null(service.Selected);
        Assert.False(service.OptionsRequested);
    }

    [Fact]
    public async Task Select_WhenSingleDepartment_SelectsItAutomatically()
    {
        Guid user = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        ContextService service = new() { Options = [new(department, "Кафедра")] };
        DepartmentController controller = Create(service, user.ToString());

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Select(CancellationToken.None));

        Assert.Equal("Home", result.ControllerName);
        Assert.Equal((user, department), service.Selected);
    }

    [Fact]
    public async Task Select_WhenMultipleDepartments_RequiresSelection()
    {
        ContextService service = new() { Options = [new(Guid.NewGuid(), "Перша"), new(Guid.NewGuid(), "Друга")] };
        ViewResult result = Assert.IsType<ViewResult>(await Create(service, Guid.NewGuid().ToString()).Select(CancellationToken.None));

        DepartmentSelectViewModel model = Assert.IsType<DepartmentSelectViewModel>(result.Model);
        Assert.Equal(2, model.Departments.Count);
        Assert.Null(service.Selected);
    }

    [Fact]
    public async Task Select_Post_StoresSelectedDepartmentForCurrentUser()
    {
        Guid user = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        ContextService service = new() { Allowed = true };

        Assert.IsType<RedirectToActionResult>(await Create(service, user.ToString()).Select(department, CancellationToken.None));
        Assert.Equal((user, department), service.Selected);
    }

    [Fact]
    public async Task Select_WhenUserIdInvalid_DoesNotRequestOptions()
    {
        ContextService service = new();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Create(service, "invalid").Select(CancellationToken.None));
        Assert.False(service.OptionsRequested);
    }

    private static DepartmentController Create(ContextService service, string userId) => new(service)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "test")),
            },
        },
    };

    private sealed class ContextService : IDepartmentContextService
    {
        public bool Allowed { get; init; } = true;
        public IReadOnlyList<DepartmentSelectOption> Options { get; init; } = [];
        public (Guid, Guid)? Selected { get; private set; }
        public bool OptionsRequested { get; private set; }
        public bool CanAccessAdminArea(ClaimsPrincipal user) => Allowed;
        public Task<IReadOnlyList<DepartmentSelectOption>> GetAdminSelectOptionsAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            OptionsRequested = true;
            return Task.FromResult(Options);
        }
        public Task SetAdminDepartmentAsync(HttpContext context, Guid userId, Guid departmentId, CancellationToken cancellationToken = default)
        {
            Selected = (userId, departmentId);
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<DepartmentSelectOption>> GetEmployeeSelectOptionsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IActionResult?> EnsureAdminContextAsync(HttpContext context, Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IActionResult?> EnsureEmployeeContextAsync(HttpContext context, Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SetEmployeeDepartmentAsync(HttpContext context, Guid userId, Guid departmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
