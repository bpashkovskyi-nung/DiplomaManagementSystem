using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Web.Secretary;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Areas.Secretary.Controllers;

public sealed class DashboardController(
    ISecretarySessionService sessionService,
    ISecretaryAccessService accessService) : SecretaryControllerBase(sessionService, accessService)
{
    [HttpGet]
    public IActionResult Index() => RedirectToAction("Index", "Diplomas");
}
