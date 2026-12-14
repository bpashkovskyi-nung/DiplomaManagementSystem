using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class DepartmentContextServiceTests
{
    [Fact]
    public async Task EnsureAdminContext_MultipleAssignments_RedirectsToSelect()
    {
        TestContext context = await CreateContextAsync();
        var userId = Guid.NewGuid();
        context.Authorization.SetAdminDepartments(userId, context.DepartmentAId, context.DepartmentBId);
        DefaultHttpContext httpContext = CreateAdminHttpContext(userId);

        IActionResult? result = await context.Service.EnsureAdminContextAsync(httpContext, userId);

        RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Select", redirect.ActionName);
        Assert.Equal("Department", redirect.ControllerName);
        Assert.Equal("Admin", redirect.RouteValues?["area"]);
    }

    [Fact]
    public async Task EnsureAdminContext_SingleAssignment_AutoSetsDepartmentCookie()
    {
        TestContext context = await CreateContextAsync();
        var userId = Guid.NewGuid();
        context.Authorization.SetAdminDepartments(userId, context.DepartmentAId);
        DefaultHttpContext httpContext = CreateAdminHttpContext(userId);

        IActionResult? result = await context.Service.EnsureAdminContextAsync(httpContext, userId);

        Assert.Null(result);
        string setCookie = httpContext.Response.Headers.SetCookie.ToString();
        Assert.Contains("dms.dept=", setCookie, StringComparison.Ordinal);
        Assert.Contains(context.DepartmentAId.ToString(), setCookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetAdminSelectOptions_ReturnsAssignedDepartmentsInFacultyAndNameOrder()
    {
        TestContext context = await CreateContextAsync();
        Guid userId = Guid.NewGuid();
        context.Authorization.SetAdminDepartments(userId, context.DepartmentBId, context.DepartmentAId);

        IReadOnlyList<DepartmentSelectOption> options = await context.Service.GetAdminSelectOptionsAsync(userId);

        Assert.Equal([context.DepartmentAId, context.DepartmentBId], options.Select(option => option.Id));
        Assert.Contains("Факультет A — Кафедра A", options[0].Label, StringComparison.Ordinal);
        Assert.Contains("Факультет B — Кафедра B", options[1].Label, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetEmployeeSelectOptions_UsesEmployeeMemberships()
    {
        TestContext context = await CreateContextAsync();
        Guid userId = Guid.NewGuid();
        context.Authorization.SetEmployeeDepartments(userId, context.DepartmentBId);

        IReadOnlyList<DepartmentSelectOption> options = await context.Service.GetEmployeeSelectOptionsAsync(userId);

        Assert.Collection(options, option => Assert.Equal(context.DepartmentBId, option.Id));
    }

    [Fact]
    public async Task EnsureEmployeeContext_MultipleMembershipsRedirectsToSelection()
    {
        TestContext context = await CreateContextAsync();
        Guid userId = Guid.NewGuid();
        context.Authorization.SetEmployeeDepartments(userId, context.DepartmentAId, context.DepartmentBId);

        IActionResult? result = await context.Service.EnsureEmployeeContextAsync(new DefaultHttpContext(), userId);

        RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Select", redirect.ActionName);
        Assert.Equal("Department", redirect.ControllerName);
        Assert.Equal("Employee", redirect.RouteValues?["area"]);
    }

    [Fact]
    public async Task EnsureEmployeeContext_WithoutMembershipsForbidsAccess()
    {
        TestContext context = await CreateContextAsync();

        IActionResult? result = await context.Service.EnsureEmployeeContextAsync(new DefaultHttpContext(), Guid.NewGuid());

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task EnsureAdminContext_InvalidSelectedDepartmentClearsSelectionAndForbids()
    {
        TestContext context = await CreateContextAsync();
        Guid userId = Guid.NewGuid();
        context.DepartmentContext.CurrentDepartmentId = context.DepartmentAId;
        DefaultHttpContext httpContext = CreateAdminHttpContext(userId);

        IActionResult? result = await context.Service.EnsureAdminContextAsync(httpContext, userId);

        Assert.IsType<ForbidResult>(result);
        Assert.Contains("dms.dept=", httpContext.Response.Headers.SetCookie.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EnsureAdminContext_WithoutAdminRoleForbidsAccess()
    {
        TestContext context = await CreateContextAsync();

        IActionResult? result = await context.Service.EnsureAdminContextAsync(new DefaultHttpContext(), Guid.NewGuid());

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task EnsureAdminContext_NonTenantSuperAdminSelectsConfiguredDefaultDepartment()
    {
        TestContext context = await CreateContextAsync(multiTenant: false, departmentName: "Кафедра A");
        Guid userId = Guid.NewGuid();
        context.Authorization.SetSuperAdmin(userId);
        DefaultHttpContext httpContext = CreateAdminHttpContext(userId, RoleNames.SuperAdmin);

        IActionResult? result = await context.Service.EnsureAdminContextAsync(httpContext, userId);

        Assert.Null(result);
        Assert.Contains(context.DepartmentAId.ToString(), httpContext.Response.Headers.SetCookie.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetAdminSelectOptions_SuperAdminImpersonationUsesCurrentDepartment()
    {
        TestContext context = await CreateContextAsync();
        Guid userId = Guid.NewGuid();
        context.Authorization.SetSuperAdmin(userId);
        context.DepartmentContext.CurrentDepartmentId = context.DepartmentBId;
        context.DepartmentContext.IsSuperAdminImpersonating = true;

        IReadOnlyList<DepartmentSelectOption> options = await context.Service.GetAdminSelectOptionsAsync(userId);

        Assert.Collection(options, option => Assert.Equal(context.DepartmentBId, option.Id));
    }

    [Fact]
    public async Task SetEmployeeDepartment_AuthorizedMemberWritesDepartmentCookie()
    {
        TestContext context = await CreateContextAsync();
        Guid userId = Guid.NewGuid();
        context.Authorization.SetEmployeeDepartments(userId, context.DepartmentAId);
        DefaultHttpContext httpContext = new();

        await context.Service.SetEmployeeDepartmentAsync(httpContext, userId, context.DepartmentAId);

        Assert.Contains(context.DepartmentAId.ToString(), httpContext.Response.Headers.SetCookie.ToString(), StringComparison.Ordinal);
    }

    private static DefaultHttpContext CreateAdminHttpContext(Guid userId, string role = RoleNames.Admin)
    {
        DefaultHttpContext httpContext = new();
        httpContext.User = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity(
            [
                new System.Security.Claims.Claim(
                    System.Security.Claims.ClaimTypes.NameIdentifier,
                    userId.ToString()),
                new System.Security.Claims.Claim(
                    System.Security.Claims.ClaimTypes.Role,
                    role),
            ],
            authenticationType: "test"));
        return httpContext;
    }

    private static async Task<TestContext> CreateContextAsync(
        bool multiTenant = true,
        string departmentName = "",
        string departmentAName = "Кафедра A")
    {
        string databaseName = Guid.NewGuid().ToString();
        ServiceCollection services = new();
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(databaseName));
        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());
        FakeDepartmentAuthorizationService authorization = new();
        services.AddSingleton(authorization);
        services.AddSingleton<IDepartmentAuthorizationService>(authorization);
        TestDepartmentContext departmentContext = new();
        services.AddSingleton(departmentContext);
        services.AddSingleton<IDepartmentContext>(departmentContext);
        services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
        services.AddSingleton<IOptions<DepartmentOptions>>(Options.Create(new DepartmentOptions
        {
            SelectedDepartmentCookieName = "dms.dept",
            DepartmentCookieExpirationDays = 30,
        }));
        services.AddSingleton<IOptions<FeatureFlagsOptions>>(Options.Create(new FeatureFlagsOptions { MultiTenant = multiTenant }));
        services.AddSingleton<IOptions<OrganizationOptions>>(Options.Create(new OrganizationOptions { DepartmentName = departmentName }));
        services.AddScoped<IDepartmentSessionService, DepartmentSessionService>();
        services.AddScoped<IDepartmentContextService, DepartmentContextService>();

        ServiceProvider provider = services.BuildServiceProvider();
        ApplicationDbContext dbContext = provider.GetRequiredService<ApplicationDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Faculty facultyA = new()
        {
            Id = Guid.NewGuid(),
            Name = "Факультет A",
            IsActive = true,
            CreatedAt = now,
        };
        Faculty facultyB = new()
        {
            Id = Guid.NewGuid(),
            Name = "Факультет B",
            IsActive = true,
            CreatedAt = now,
        };
        Department departmentA = new()
        {
            Id = Guid.NewGuid(),
            FacultyId = facultyA.Id,
            Name = departmentAName,
            IsActive = true,
            CreatedAt = now,
        };
        Department departmentB = new()
        {
            Id = Guid.NewGuid(),
            FacultyId = facultyB.Id,
            Name = "Кафедра B",
            IsActive = true,
            CreatedAt = now,
        };

        dbContext.Faculties.AddRange(facultyA, facultyB);
        dbContext.Departments.AddRange(departmentA, departmentB);
        await dbContext.SaveChangesAsync();

        var httpContextAccessor = (HttpContextAccessor)provider.GetRequiredService<IHttpContextAccessor>();
        httpContextAccessor.HttpContext = new DefaultHttpContext();

        return new TestContext(
            provider.GetRequiredService<IDepartmentContextService>(),
            authorization,
            departmentContext,
            departmentA.Id,
            departmentB.Id);
    }

    private sealed record TestContext(
        IDepartmentContextService Service,
        FakeDepartmentAuthorizationService Authorization,
        TestDepartmentContext DepartmentContext,
        Guid DepartmentAId,
        Guid DepartmentBId);

    private sealed class TestDepartmentContext : IDepartmentContext
    {
        public Guid? CurrentDepartmentId { get; set; }

        public bool IsSuperAdminImpersonating { get; set; }
    }
}
