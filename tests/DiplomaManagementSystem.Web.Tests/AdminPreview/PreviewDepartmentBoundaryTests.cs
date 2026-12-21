using System.Security.Claims;

using DiplomaManagementSystem.Application.AdminPreview.Contracts;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Controllers;
using DiplomaManagementSystem.Web.Tests.Support;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.AdminPreview;

public sealed class PreviewDepartmentBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetUser_WhenEmployeeOutsideDepartmentOrNotSecretary_DoesNotImpersonate(bool secretary)
    {
        Guid user = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Services services = new() { Department = department, Active = secretary };
        Preview preview = new(secretary ? AdminPreviewMode.Secretary : AdminPreviewMode.Employee);
        DefaultHttpContext http = new();
        AdminPreviewController controller = new(
            preview, null!, new Lookup(user), services, services, services, null!, new PreviewTestUserManager(),
            Options.Create(new FeatureFlagsOptions()))
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SetUser(user));

        Assert.Equal(nameof(AdminPreviewController.SelectUser), result.ActionName);
        Assert.Equal(secretary ? "Обрано користувача без ролі секретаря для цього режиму перегляду." : "Обрано викладача з іншої кафедри.", controller.TempData["Error"]);
        Assert.Equal((user, department), services.CheckedEmployee);
        Assert.Equal(secretary, services.CheckedSecretary);
        Assert.Null(preview.Impersonated);
    }

    [Fact]
    public async Task SetUser_ActiveDepartmentEmployee_SetsImpersonationAndRedirectsToEmployeeDiplomas()
    {
        Guid user = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Services services = new() { Department = department, Active = true };
        Preview preview = new(AdminPreviewMode.Employee);
        DefaultHttpContext http = new();
        AdminPreviewController controller = new(
            preview, null!, new Lookup(user), services, services, services, null!, new PreviewTestUserManager(),
            Options.Create(new FeatureFlagsOptions()))
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SetUser(user));

        Assert.Equal(user, preview.Impersonated);
        Assert.Equal((user, department), services.CheckedEmployee);
        Assert.False(services.CheckedSecretary);
        Assert.Equal("Diplomas", result.ControllerName);
        Assert.Equal("Employee", result.RouteValues!["area"]);
    }
    [Fact]
    public async Task SetUser_ActiveSecretary_ImpersonatesAndOpensSecretaryDiplomas()
    {
        Guid user = Guid.NewGuid();
        Services services = new() { Department = Guid.NewGuid(), Active = true, Secretary = true };
        Preview preview = new(AdminPreviewMode.Secretary);
        DefaultHttpContext http = new();
        ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        DefenceSession session = new() { Id = Guid.NewGuid(), DepartmentId = services.Department!.Value };
        db.AnnualRoleAssignments.Add(new AnnualRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = user,
            DefenceSessionId = session.Id,
            DefenceSession = session,
            RoleType = AnnualRoleType.ExamCommissionSecretary,
        });
        await db.SaveChangesAsync();
        AdminPreviewController controller = new(
            preview, null!, new Lookup(user), services, services, services, db, new PreviewTestUserManager(),
            Options.Create(new FeatureFlagsOptions()))
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SetUser(user));

        Assert.Equal(user, preview.Impersonated);
        Assert.True(services.CheckedSecretary);
        Assert.Equal("Diplomas", result.ControllerName);
        Assert.Equal("Secretary", result.RouteValues!["area"]);
    }
    [Fact]
    public async Task SetUser_WhenEmployeeLacksIdentityRole_DoesNotImpersonate()
    {
        Guid user = Guid.NewGuid();
        Services services = new() { Department = Guid.NewGuid(), Active = true };
        Preview preview = new(AdminPreviewMode.Employee);
        DefaultHttpContext http = new();
        AdminPreviewController controller = new(
            preview, null!, new Lookup(user), services, services, services, null!, new PreviewTestUserManager(false),
            Options.Create(new FeatureFlagsOptions()))
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SetUser(user));

        Assert.Equal(nameof(AdminPreviewController.SelectUser), result.ActionName);
        Assert.Equal("Користувач не має потрібної ролі для цього режиму перегляду.", controller.TempData["Error"]);
        Assert.Null(preview.Impersonated);
        Assert.Null(services.CheckedEmployee);
    }

    [Theory]
    [InlineData(nameof(AdminPreviewController.Set))]
    [InlineData(nameof(AdminPreviewController.SetUser))]
    public void PostActions_RequireAntiforgeryToken(string action)
    {
        System.Reflection.MethodInfo method = typeof(AdminPreviewController).GetMethod(action)!;
        Assert.True(Attribute.IsDefined(method, typeof(ValidateAntiForgeryTokenAttribute)));
        Assert.True(Attribute.IsDefined(method, typeof(HttpPostAttribute)));
    }
    private sealed class Lookup(Guid user) : IAdminPreviewUserLookup
    {
        public Task<AdminPreviewUserProfile?> FindAsync(Guid id, CancellationToken cancellationToken = default)
        {
            Assert.Equal(user, id);
            return Task.FromResult<AdminPreviewUserProfile?>(new(user, "ПІБ", null, UserKind.Employee));
        }
    }

    private sealed class Preview(AdminPreviewMode mode) : IAdminPreviewService
    {
        public Guid? Impersonated { get; private set; }
        public AdminPreviewMode GetMode(HttpContext httpContext, ClaimsPrincipal? user = null) => mode;
        public void SetMode(HttpContext httpContext, AdminPreviewMode value) => throw new NotSupportedException();
        public Guid? GetImpersonatedUserId(HttpContext httpContext, ClaimsPrincipal? user = null) => Impersonated;
        public void SetImpersonatedUserId(HttpContext httpContext, Guid userId) => Impersonated = userId;
        public void ClearImpersonation(HttpContext httpContext) => throw new NotSupportedException();
        public bool RequiresImpersonation(AdminPreviewMode value) => true;
        public bool HasImpersonation(HttpContext httpContext, ClaimsPrincipal? user = null) => Impersonated.HasValue;
        public bool IsAdmin(ClaimsPrincipal user, HttpContext? httpContext = null) => true;
        public bool IsActivePreview(HttpContext httpContext) => true;
        public string GetModeDisplayName(AdminPreviewMode value) => value.ToString();
    }

    private sealed class Services : IUserDisplayQueries, IDepartmentContext, ISecretaryAccessService
    {
        public Guid? Department { get; init; }
        public bool Active { get; init; }
        public bool Secretary { get; init; }
        public (Guid, Guid)? CheckedEmployee { get; private set; }
        public bool CheckedSecretary { get; private set; }
        public Guid? CurrentDepartmentId => Department;
        public bool IsSuperAdminImpersonating => true;
        public Task<bool> IsActiveDepartmentEmployeeAsync(Guid userId, Guid departmentId, CancellationToken cancellationToken = default)
        {
            CheckedEmployee = (userId, departmentId);
            return Task.FromResult(Active);
        }
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            CheckedSecretary = true;
            return Task.FromResult(Secretary);
        }
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Dictionary<Guid, ApplicationUser>> LoadUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Dictionary<Guid, string>> LoadFullNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Dictionary<Guid, string>> LoadStudyGroupNamesAsync(IReadOnlyCollection<Guid> studyGroupIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Dictionary<Guid, StudentDisplayInfo>> LoadStudentDisplaysAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<UserOption>> LoadEmployeeOptionsForDepartmentAsync(Guid departmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<StudentStorageContext?> GetStudentStorageContextAsync(Guid studentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
