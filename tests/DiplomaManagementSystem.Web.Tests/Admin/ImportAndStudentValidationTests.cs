using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Areas.Student.Controllers;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class ImportAndStudentValidationTests
{
    [Fact]
    public async Task EmployeesImport_NoFile_ReturnsFormErrorBeforeImport()
    {
        ImportController controller = new(null!, null!, null!, null!);
        ImportEmployeesViewModel model = new();

        ViewResult result = Assert.IsType<ViewResult>(await controller.Employees(model, CancellationToken.None));

        Assert.Same(model, result.Model);
        Assert.False(controller.ModelState.IsValid);
        Assert.Null(model.Result);
    }

    [Fact]
    public async Task RequestDefenceDate_InvalidRequest_RedirectsWithoutCallingService()
    {
        InlineValidator<RequestDefenceDateDto> validator = new();
        validator.RuleFor(request => request.DiplomaId).NotEmpty().WithMessage("Required");
        DefaultHttpContext http = new();
        DiplomaController controller = new(null!, null!, null!, null!, validator)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider())
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.RequestDefenceDate(new RequestDefenceDateDto(Guid.Empty, Guid.NewGuid()), CancellationToken.None));

        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Required", controller.TempData["Error"]);
    }
}
