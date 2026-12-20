using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Controllers;

public class HomeController(
    ISecretaryAccessService secretaryAccessService,
    IAdminPreviewService adminPreviewService,
    IOptions<FeatureFlagsOptions> featureFlags) : Controller
{
    [AllowAnonymous]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return View();
        }

        if (adminPreviewService.IsAdmin(User))
        {
            AdminPreviewMode mode = adminPreviewService.GetMode(HttpContext);
            if (adminPreviewService.RequiresImpersonation(mode)
                && !adminPreviewService.HasImpersonation(HttpContext))
            {
                return RedirectToAction("SelectUser", "AdminPreview", new { mode });
            }

            return mode switch
            {
                AdminPreviewMode.SuperAdmin when featureFlags.Value.MultiTenant =>
                    RedirectToAction("Index", "Home", new { area = "SuperAdmin" }),
                AdminPreviewMode.Student => RedirectToAction("Index", "Diploma", new { area = "Student" }),
                AdminPreviewMode.Secretary => RedirectToAction("Index", "Diplomas", new { area = "Secretary" }),
                AdminPreviewMode.Employee => await RedirectEmployeePreviewAsync(),
                _ => RedirectToAction("Index", "Home", new { area = "Admin" }),
            };
        }

        string? userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdValue is not null
            && Guid.TryParse(userIdValue, out Guid userId)
            && await secretaryAccessService.IsSecretaryAsync(userId, cancellationToken))
        {
            return RedirectToAction("Index", "Diplomas", new { area = "Secretary" });
        }

        if (User.IsInRole(RoleNames.Student))
        {
            return RedirectToAction("Index", "Diploma", new { area = "Student" });
        }

        if (User.IsInRole(RoleNames.Employee))
        {
            return RedirectToAction("Index", "Diplomas", new { area = "Employee" });
        }

        return View();
    }

    private Task<IActionResult> RedirectEmployeePreviewAsync()
    {
        return Task.FromResult<IActionResult>(RedirectToAction("Index", "Diplomas", new { area = "Employee" }));
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Modules(CancellationToken cancellationToken)
    {
        if (User.IsInRole(RoleNames.SuperAdmin) && featureFlags.Value.MultiTenant
            && !adminPreviewService.HasImpersonation(HttpContext))
        {
            return RedirectToAction("Index", "Home", new { area = "SuperAdmin" });
        }

        ModuleCardViewModel[] definitions =
        [
            new("Адміністрування системи", "Факультети та кафедри університету.", "buildings", "SuperAdmin", "Home", AdminPreviewMode.SuperAdmin),
            new("Кафедра", "Керування даними та процесами кафедри.", "building", "Admin", "Home", AdminPreviewMode.Admin),
            new("Секретар", "Організація захистів та підготовка документів.", "clipboard-check", "Secretary", "Diplomas", AdminPreviewMode.Secretary),
            new("Викладач", "Роботи студентів і завдання викладача.", "person-workspace", "Employee", "Diplomas", AdminPreviewMode.Employee),
            new("Студент", "Тема, документи та поступ випускової роботи.", "mortarboard", "Student", "Diploma", AdminPreviewMode.Student),
        ];

        if (adminPreviewService.IsAdmin(User, HttpContext) && !adminPreviewService.HasImpersonation(HttpContext))
        {
            return View(definitions.Where(module =>
                module.PreviewMode != AdminPreviewMode.SuperAdmin || featureFlags.Value.MultiTenant).ToList());
        }

        string? userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        bool isSecretary = userIdValue is not null
                           && Guid.TryParse(userIdValue, out Guid userId)
                           && await secretaryAccessService.IsSecretaryAsync(userId, cancellationToken);

        return View(definitions.Where(module => module.Area switch
        {
            "Admin" => !adminPreviewService.HasImpersonation(HttpContext) && User.IsInRole(RoleNames.Admin),
            "Secretary" => isSecretary,
            "Employee" => User.IsInRole(RoleNames.Employee),
            "Student" => User.IsInRole(RoleNames.Student),
            _ => false,
        }).Select(module => module with { PreviewMode = null }).ToList());
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
