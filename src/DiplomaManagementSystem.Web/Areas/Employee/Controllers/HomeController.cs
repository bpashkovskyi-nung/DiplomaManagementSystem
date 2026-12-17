using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Areas.Employee.Controllers;

public sealed class HomeController : EmployeeControllerBase
{
    [HttpGet]
    public IActionResult Index() => RedirectToAction("Index", "Diplomas", new { area = "Employee" });
}
