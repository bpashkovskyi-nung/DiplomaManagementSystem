using DiplomaManagementSystem.Application.AdminPreview.Contracts;
using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Controllers;

[Authorize]
public sealed class AdminPreviewController(
    IAdminPreviewService adminPreviewService,
    IAdminPreviewUserPickerService userPickerService,
    IAdminPreviewUserLookup adminPreviewUserLookup,
    ISecretaryAccessService secretaryAccessService,
    IUserDisplayQueries userDisplayQueries,
    IDepartmentContext departmentContext,
    IApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    IOptions<FeatureFlagsOptions> featureFlags) : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenWorkRole(AdminPreviewMode mode, CancellationToken cancellationToken)
    {
        if (adminPreviewService.IsAdmin(User, HttpContext)
            || !await WorkRoleAccess.CanUseAsync(User, mode, secretaryAccessService, cancellationToken))
        {
            return Forbid();
        }

        return mode switch
        {
            AdminPreviewMode.Student => RedirectToAction("Index", "Diploma", new { area = "Student" }),
            AdminPreviewMode.Secretary => RedirectToAction("Index", "Diplomas", new { area = "Secretary" }),
            AdminPreviewMode.Employee => RedirectToAction("Index", "Diplomas", new { area = "Employee" }),
            _ => Forbid(),
        };
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Set(
        AdminPreviewMode mode,
        string? returnUrl = null,
        CancellationToken cancellationToken = default)
    {
        if (!adminPreviewService.IsAdmin(User, HttpContext))
        {
            return Forbid();
        }

        if (!Enum.IsDefined(mode))
        {
            return BadRequest();
        }

        AdminPreviewMode normalizedMode = AdminPreviewModeRules.Normalize(mode);
        Guid? selectedUserId = adminPreviewService.GetImpersonatedUserId(HttpContext);
        bool keepSelection = selectedUserId is Guid id
            && adminPreviewService.RequiresImpersonation(normalizedMode)
            && await IsValidSelectionAsync(id, normalizedMode, cancellationToken);
        adminPreviewService.SetMode(HttpContext, normalizedMode);
        if (keepSelection && selectedUserId is Guid selectedId)
        {
            adminPreviewService.SetImpersonatedUserId(HttpContext, selectedId);
        }

        string? safeReturnUrl = ResolveReturnUrl(returnUrl, normalizedMode);

        if (adminPreviewService.RequiresImpersonation(normalizedMode) && !keepSelection)
        {
            return RedirectToAction(nameof(SelectUser), new { mode = normalizedMode, returnUrl = safeReturnUrl });
        }

        return await RedirectToLocalAsync(safeReturnUrl, normalizedMode, cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> SelectUser(
        AdminPreviewMode mode,
        string? returnUrl = null,
        CancellationToken cancellationToken = default)
    {
        if (!adminPreviewService.IsAdmin(User, HttpContext))
        {
            return Forbid();
        }

        AdminPreviewMode normalizedMode = AdminPreviewModeRules.Normalize(mode);
        if (!adminPreviewService.RequiresImpersonation(normalizedMode))
        {
            return RedirectToAction("Index", "Home");
        }

        AdminPreviewMode currentMode = adminPreviewService.GetMode(HttpContext);
        if (currentMode != normalizedMode)
        {
            return RedirectToAction("Index", "Home");
        }

        UserKind userKind = normalizedMode == AdminPreviewMode.Student ? UserKind.Student : UserKind.Employee;
        IReadOnlyList<AdminPreviewUserOption> users = await userPickerService.GetUsersAsync(userKind, cancellationToken);

        if (normalizedMode == AdminPreviewMode.Secretary)
        {
            users = users
                .Where(user => user.Subtitle is not null
                               && user.Subtitle.Contains("Секретар", StringComparison.Ordinal))
                .ToList();
        }

        AdminPreviewSelectUserViewModel model = new()
        {
            Mode = normalizedMode,
            ModeDisplay = adminPreviewService.GetModeDisplayName(normalizedMode),
            ReturnUrl = ResolveReturnUrl(returnUrl, normalizedMode) ?? string.Empty,
            Users = users
                .Select(user => new AdminPreviewUserListItemViewModel
                {
                    Id = user.Id,
                    FullName = user.FullName,
                    Email = user.Email,
                    Subtitle = user.Subtitle,
                })
                .ToList(),
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetUser(
        Guid userId,
        string? returnUrl = null,
        CancellationToken cancellationToken = default)
    {
        if (!adminPreviewService.IsAdmin(User, HttpContext))
        {
            return Forbid();
        }

        AdminPreviewMode mode = adminPreviewService.GetMode(HttpContext);
        if (!adminPreviewService.RequiresImpersonation(mode))
        {
            return RedirectToAction("Index", "Home");
        }

        string? error = await ValidateSelectionAsync(userId, mode, cancellationToken);
        if (error is not null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(SelectUser), new { mode, returnUrl = ResolveReturnUrl(returnUrl, mode) });
        }
        adminPreviewService.SetImpersonatedUserId(HttpContext, userId);
        return await RedirectToLocalAsync(ResolveReturnUrl(returnUrl, mode), mode, cancellationToken);
    }

    private async Task<bool> IsValidSelectionAsync(Guid userId, AdminPreviewMode mode, CancellationToken cancellationToken) =>
        await ValidateSelectionAsync(userId, mode, cancellationToken) is null;

    private async Task<string?> ValidateSelectionAsync(Guid userId, AdminPreviewMode mode, CancellationToken cancellationToken)
    {
        UserKind expectedKind = mode == AdminPreviewMode.Student ? UserKind.Student : UserKind.Employee;
        AdminPreviewUserProfile? user = await adminPreviewUserLookup.FindAsync(userId, cancellationToken);

        if (user is null || user.UserKind != expectedKind)
        {
            return "Обрано недійсного користувача для цього режиму перегляду.";
        }

        ApplicationUser? identityUser = await userManager.FindByIdAsync(userId.ToString());
        string requiredRole = expectedKind == UserKind.Student ? RoleNames.Student : RoleNames.Employee;
        if (identityUser is null || !await userManager.IsInRoleAsync(identityUser, requiredRole))
        {
            return "Користувач не має потрібної ролі для цього режиму перегляду.";
        }

        Guid? scopedDepartmentId = departmentContext.CurrentDepartmentId;
        if (scopedDepartmentId is not Guid departmentId)
        {
            return "Оберіть кафедру перед impersonation.";
        }

        if (expectedKind == UserKind.Employee
            && !await userDisplayQueries.IsActiveDepartmentEmployeeAsync(userId, departmentId, cancellationToken))
        {
            return "Обрано викладача з іншої кафедри.";
        }

        if (expectedKind == UserKind.Student
            && !await dbContext.Users.AsNoTracking().AnyAsync(
                item => item.Id == userId
                        && item.UserKind == UserKind.Student
                        && item.DefenceSession != null
                        && item.DefenceSession.DepartmentId == departmentId,
                cancellationToken))
        {
            return "Обрано студента з іншої кафедри.";
        }

        if (mode == AdminPreviewMode.Secretary
            && (!await secretaryAccessService.IsSecretaryAsync(userId, cancellationToken)
                || !await dbContext.AnnualRoleAssignments.AsNoTracking().AnyAsync(
                    assignment => assignment.EmployeeId == userId
                        && assignment.RoleType == AnnualRoleType.ExamCommissionSecretary
                        && assignment.DefenceSession.DepartmentId == departmentId,
                    cancellationToken)))
        {
            return "Обрано користувача без ролі секретаря для цього режиму перегляду.";
        }

        return null;
    }

    private string? ResolveReturnUrl(string? returnUrl, AdminPreviewMode mode)
    {
        if (returnUrl is null || !Url.IsLocalUrl(returnUrl))
        {
            return null;
        }

        return AdminPreviewRedirectRules.IsReturnUrlValidForMode(returnUrl, mode)
            ? returnUrl
            : null;
    }

    private async Task<IActionResult> RedirectToLocalAsync(
        string? returnUrl,
        AdminPreviewMode? mode = null,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(returnUrl))
        {
            return Redirect(returnUrl);
        }

        AdminPreviewMode effectiveMode = mode ?? adminPreviewService.GetMode(HttpContext);
        if (AdminPreviewModeRules.IsSecretaryPreviewMode(effectiveMode)
            && adminPreviewService.GetImpersonatedUserId(HttpContext) is Guid secretaryId
            && await secretaryAccessService.IsSecretaryAsync(secretaryId, cancellationToken))
        {
            return RedirectToAction("Index", "Diplomas", new { area = "Secretary" });
        }

        return AdminPreviewModeRules.Normalize(effectiveMode) switch
        {
            AdminPreviewMode.SuperAdmin when featureFlags.Value.MultiTenant =>
                RedirectToAction("Index", "Home", new { area = "SuperAdmin" }),
            AdminPreviewMode.Student => RedirectToAction("Index", "Diploma", new { area = "Student" }),
            AdminPreviewMode.Secretary => RedirectToAction("Index", "Diplomas", new { area = "Secretary" }),
            AdminPreviewMode.Employee => RedirectToAction("Index", "Diplomas", new { area = "Employee" }),
            _ => RedirectToAction("Index", "Home", new { area = "Admin" }),
        };
    }
}
