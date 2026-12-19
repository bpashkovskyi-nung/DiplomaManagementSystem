using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Employee.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class ReviewerValidationBoundaryTests
{
    [Fact]
    public async Task Complete_InvalidDiploma_RedirectsToAssignmentsWithoutService()
    {
        InlineValidator<CompleteCheckpointDto> validator = new();
        validator.RuleFor(dto => dto.DiplomaId).NotEmpty().WithMessage("Required");
        DefaultHttpContext http = new();
        ReviewerController controller = new(null!, null!, validator)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider())
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Complete(new CompleteCheckpointViewModel(), CancellationToken.None));

        Assert.Equal("Assignments", result.ActionName);
        Assert.Equal("Required", controller.TempData["Error"]);
    }
}
