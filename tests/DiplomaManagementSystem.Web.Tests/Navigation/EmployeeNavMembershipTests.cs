using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.ViewComponents;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class EmployeeNavMembershipTests
{
    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(false, true, 2)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 0)]
    public async Task Invoke_WithoutValidDepartment_DoesNotLoadHome(bool selected, bool multiple, int count)
    {
        Guid id = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Membership authorization = new(count == 0 ? [] : multiple ? [Guid.NewGuid(), Guid.NewGuid()] : [Guid.NewGuid()]);
        Department context = new() { CurrentDepartmentId = selected ? department : null };
        HttpContext http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, id.ToString()),
                new Claim(ClaimTypes.Role, RoleNames.Employee),
            ], "test")),
        };
        EmployeeNavViewComponent component = new(
            new AdminPreviewService(Options.Create(new FeatureFlagsOptions())),
            context, authorization, new NoHome())
        {
            ViewComponentContext = new ViewComponentContext { ViewContext = new ViewContext { HttpContext = http, RouteData = new RouteData() } },
        };

        Assert.IsType<ViewViewComponentResult>(await component.InvokeAsync());
        Assert.Equal(id, authorization.CheckedId);
    }

    private sealed class Department : IDepartmentContext
    {
        public Guid? CurrentDepartmentId { get; set; }
        public bool IsSuperAdminImpersonating => false;
    }

    private sealed class Membership(IReadOnlyList<Guid> ids) : IDepartmentAuthorizationService
    {
        public Guid? CheckedId { get; private set; }
        public Task<IReadOnlyList<Guid>> GetEmployeeDepartmentIdsAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            CheckedId = userId;
            return Task.FromResult(ids);
        }
        public Task<bool> IsSuperAdminAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAdminDepartmentIdsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task EnsureDepartmentAdminAccessAsync(Guid userId, Guid departmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task EnsureDepartmentEmployeeAccessAsync(Guid userId, Guid departmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task EnsureSessionInDepartmentAsync(Guid sessionId, Guid departmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class NoHome : IEmployeeHomeService
    {
        public Task<EmployeeHomeDto> GetHomeAsync(Guid employeeId, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Unexpected home query");
        public Task<EmployeeHomeDto> GetSidebarAsync(Guid employeeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
