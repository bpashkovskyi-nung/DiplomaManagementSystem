using System.Security.Claims;

using DiplomaManagementSystem.Application.AdminPreview.Contracts;
using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Controllers;
using DiplomaManagementSystem.Web.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests;

public sealed class AdminPreviewControllerTests
{
    [Theory]
    [InlineData("https://example.invalid/Admin/Home", null)]
    [InlineData("//example.invalid/Admin/Home", null)]
    [InlineData("/Account/AccessDenied", null)]
    [InlineData("/Student/Diploma", null)]
    [InlineData("/Admin/DefenceSessions?departmentId=123", "/Admin/DefenceSessions?departmentId=123")]
    public async Task Set_AdminMode_RejectsUnsafeOrIncompatibleReturnUrls(string returnUrl, string? expected)
    {
        AdminPreviewService preview = new(Options.Create(new FeatureFlagsOptions { MultiTenant = true }));
        AdminPreviewController controller = CreateController(preview, new FakePickerService(), new FakeUserLookup(), AdminPreviewMode.Admin);

        IActionResult result = await controller.Set(AdminPreviewMode.Admin, returnUrl);

        if (expected is not null)
        {
            Assert.Equal(expected, Assert.IsType<RedirectResult>(result).Url);
        }
        else
        {
            RedirectToActionResult fallback = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", fallback.ActionName);
            Assert.Equal("Home", fallback.ControllerName);
            Assert.Equal("Admin", fallback.RouteValues!["area"]);
        }
    }

    [Theory]
    [InlineData("https://example.invalid/Student/Diploma")]
    [InlineData("//example.invalid/Student/Diploma")]
    [InlineData("/Employee/Home")]
    public async Task Set_StudentMode_DropsUnsafeReturnUrlBeforeUserSelection(string returnUrl)
    {
        AdminPreviewService preview = new(Options.Create(new FeatureFlagsOptions { MultiTenant = true }));
        AdminPreviewController controller = CreateController(preview, new FakePickerService(), new FakeUserLookup(), AdminPreviewMode.Admin);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Set(AdminPreviewMode.Student, returnUrl));

        Assert.Equal(nameof(AdminPreviewController.SelectUser), result.ActionName);
        Assert.Null(result.RouteValues!["returnUrl"]);
    }

    [Fact]
    public async Task Set_NormalizesModeAndRedirectsToCompatibleLocalReturnUrl()
    {
        AdminPreviewService preview = new(Options.Create(new FeatureFlagsOptions { MultiTenant = true }));
        AdminPreviewController controller = CreateController(preview, new FakePickerService(), new FakeUserLookup(), mode: AdminPreviewMode.Admin);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Set(AdminPreviewMode.Student, "/Student/Diploma"));

        Assert.Equal(nameof(AdminPreviewController.SelectUser), result.ActionName);
        Assert.Equal("/Student/Diploma", result.RouteValues!["returnUrl"]);
        Assert.Equal(AdminPreviewMode.Student, preview.GetMode(controller.HttpContext));
    }

    [Fact]
    public async Task SetUser_WhenProfileKindDoesNotMatchMode_ReturnsToPickerWithError()
    {
        Guid userId = Guid.NewGuid();
        AdminPreviewService preview = new(Options.Create(new FeatureFlagsOptions { MultiTenant = true }));
        AdminPreviewController controller = CreateController(
            preview,
            new FakePickerService(),
            new FakeUserLookup { Profile = new(userId, "Employee", "employee@example.invalid", UserKind.Employee) },
            mode: AdminPreviewMode.Student);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SetUser(userId));

        Assert.Equal(nameof(AdminPreviewController.SelectUser), result.ActionName);
        Assert.Equal("Обрано недійсного користувача для цього режиму перегляду.", controller.TempData["Error"]);
    }

    [Fact]
    public async Task SetUser_WhenDepartmentIsNotSelected_ReturnsToPickerWithError()
    {
        Guid userId = Guid.NewGuid();
        AdminPreviewService preview = new(Options.Create(new FeatureFlagsOptions { MultiTenant = true }));
        AdminPreviewController controller = CreateController(
            preview,
            new FakePickerService(),
            new FakeUserLookup { Profile = new(userId, "Employee", "employee@example.invalid", UserKind.Employee) },
            mode: AdminPreviewMode.Employee);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SetUser(userId));

        Assert.Equal(nameof(AdminPreviewController.SelectUser), result.ActionName);
        Assert.Equal("Оберіть кафедру перед impersonation.", controller.TempData["Error"]);
    }

    [Fact]
    public async Task SelectUser_SecretaryModeFiltersUsersWithoutSecretaryRoleSubtitle()
    {
        Guid secretaryId = Guid.NewGuid();
        FakePickerService picker = new()
        {
            Options =
            [
                new AdminPreviewUserOption(secretaryId, "Secretary", "secretary@example.invalid", "Секретар ДЕК"),
                new AdminPreviewUserOption(Guid.NewGuid(), "Employee", "employee@example.invalid", "Викладач"),
                new AdminPreviewUserOption(Guid.NewGuid(), "No subtitle", "no-subtitle@example.invalid", null),
            ],
        };
        AdminPreviewService preview = new(Options.Create(new FeatureFlagsOptions { MultiTenant = true }));
        AdminPreviewController controller = CreateController(preview, picker, new FakeUserLookup(), mode: AdminPreviewMode.Admin);

        preview.SetMode(controller.HttpContext, AdminPreviewMode.Secretary);
        ViewResult result = Assert.IsType<ViewResult>(await controller.SelectUser(AdminPreviewMode.Secretary));
        AdminPreviewSelectUserViewModel model = Assert.IsType<AdminPreviewSelectUserViewModel>(result.Model);

        Assert.Equal(UserKind.Employee, picker.LastUserKind);
        Assert.Collection(model.Users, user => Assert.Equal(secretaryId, user.Id));
        Assert.Equal(AdminPreviewMode.Secretary, preview.GetMode(controller.HttpContext));
    }

    private static AdminPreviewController CreateController(
        AdminPreviewService preview,
        FakePickerService picker,
        FakeUserLookup lookup,
        AdminPreviewMode mode)
    {
        DefaultHttpContext httpContext = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, RoleNames.SuperAdmin)], "test")),
        };
        httpContext.Session = new TestSession();
        preview.SetMode(httpContext, mode);
        ApplicationDbContext dbContext = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);
        AdminPreviewController controller = new(
            preview,
            picker,
            lookup,
            new FakeSecretaryAccessService(),
            new FakeUserDisplayQueries(),
            new FakeDepartmentContext(),
            dbContext,
            new PreviewTestUserManager(), Options.Create(new FeatureFlagsOptions { MultiTenant = true }))
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new TestTempDataProvider()),
            Url = new UrlHelper(new ActionContext(httpContext, new RouteData(), new ActionDescriptor())),
        };
        return controller;
    }

    private sealed class FakePickerService : IAdminPreviewUserPickerService
    {
        public IReadOnlyList<AdminPreviewUserOption> Options { get; init; } = [];
        public UserKind? LastUserKind { get; private set; }
        public Task<IReadOnlyList<AdminPreviewUserOption>> GetUsersAsync(UserKind userKind, CancellationToken cancellationToken = default)
        {
            LastUserKind = userKind;
            return Task.FromResult(Options);
        }
    }

    private sealed class FakeUserLookup : IAdminPreviewUserLookup
    {
        public AdminPreviewUserProfile? Profile { get; init; }
        public Task<AdminPreviewUserProfile?> FindAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Profile);
    }

    private sealed class FakeSecretaryAccessService : ISecretaryAccessService
    {
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SecretarySessionOptionDto>>([]);
    }

    private sealed class FakeDepartmentContext : IDepartmentContext
    {
        public Guid? CurrentDepartmentId => null;
        public bool IsSuperAdminImpersonating => false;
    }

    private sealed class FakeUserDisplayQueries : IUserDisplayQueries
    {
        public Task<Dictionary<Guid, ApplicationUser>> LoadUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) => Task.FromResult(new Dictionary<Guid, ApplicationUser>());
        public Task<Dictionary<Guid, string>> LoadFullNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) => Task.FromResult(new Dictionary<Guid, string>());
        public Task<Dictionary<Guid, string>> LoadStudyGroupNamesAsync(IReadOnlyCollection<Guid> studyGroupIds, CancellationToken cancellationToken = default) => Task.FromResult(new Dictionary<Guid, string>());
        public Task<Dictionary<Guid, StudentDisplayInfo>> LoadStudentDisplaysAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken = default) => Task.FromResult(new Dictionary<Guid, StudentDisplayInfo>());
        public Task<List<UserOption>> LoadEmployeeOptionsForDepartmentAsync(Guid departmentId, CancellationToken cancellationToken = default) => Task.FromResult(new List<UserOption>());
        public Task<bool> IsActiveDepartmentEmployeeAsync(Guid userId, Guid departmentId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<StudentStorageContext?> GetStudentStorageContextAsync(Guid studentId, CancellationToken cancellationToken = default) => Task.FromResult<StudentStorageContext?>(null);
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        private readonly Dictionary<string, object?> _values = [];
        public IDictionary<string, object?> LoadTempData(HttpContext context) => _values;
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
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
