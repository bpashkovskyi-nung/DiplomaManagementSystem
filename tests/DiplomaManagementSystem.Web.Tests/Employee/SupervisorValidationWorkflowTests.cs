using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class SupervisorValidationWorkflowTests
{
    [Fact]
    public async Task RequestDefenceDate_InvalidRequest_RedirectsBeforeIdentityOrServiceAccess()
    {
        InlineValidator<RequestDefenceDateDto> validator = new();
        validator.RuleFor(request => request.DefenceDateOptionId).NotEmpty().WithMessage("option required");
        DefaultHttpContext context = new();
        SupervisorController controller = new(null!, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, validator)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RequestDefenceDateDto request = new(Guid.NewGuid(), Guid.Empty);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.RequestDefenceDate(request, CancellationToken.None));

        Assert.Equal(nameof(SupervisorController.Details), result.ActionName);
        Assert.Equal(request.DiplomaId, result.RouteValues!["id"]);
        Assert.Equal("option required", controller.TempData["Error"]);
    }
}
