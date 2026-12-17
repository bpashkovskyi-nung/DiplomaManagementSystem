using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Student.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class SupervisorControllerTests
{
    [Fact]
    public async Task Details_WhenDiplomaNotAvailable_ReturnsNotFoundForCurrentSupervisor()
    {
        Guid supervisorId = Guid.NewGuid();
        Guid diplomaId = Guid.NewGuid();
        DetailsService details = new();
        SupervisorController controller = CreateController(supervisorId, details);

        IActionResult result = await controller.Details(diplomaId, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
        Assert.Equal(supervisorId, details.SupervisorId);
        Assert.Equal(diplomaId, details.DiplomaId);
    }

    [Fact]
    public async Task SubmitTopic_WhenValidationFails_RedirectsWithErrorBeforeWorkflow()
    {
        Guid diplomaId = Guid.NewGuid();
        SupervisorController controller = CreateController(Guid.NewGuid(), new DetailsService());

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.SubmitTopic(new SubmitTopicViewModel { DiplomaId = diplomaId }, CancellationToken.None));

        Assert.Equal(nameof(SupervisorController.Details), result.ActionName);
        Assert.Equal(diplomaId, result.RouteValues!["id"]);
        Assert.Equal("Вкажіть тему.", controller.TempData["Error"]);
    }

    private static SupervisorController CreateController(Guid supervisorId, DetailsService details)
    {
        InlineValidator<SubmitTopicForStudentDto> validator = new();
        validator.RuleFor(topic => topic.Title).NotEmpty().WithMessage("Вкажіть тему.");
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, supervisorId.ToString())], "Test")),
        };

        return new SupervisorController(
            null!, null!, details, null!, null!, null!, null!,
            null!, null!, validator, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
    }

    private sealed class DetailsService : ISupervisorDiplomaDetailsService
    {
        public Guid? SupervisorId { get; private set; }

        public Guid? DiplomaId { get; private set; }

        public Task<DiplomaDetailsDto?> GetDetailsAsync(
            Guid supervisorId, Guid diplomaId, CancellationToken cancellationToken = default)
        {
            SupervisorId = supervisorId;
            DiplomaId = diplomaId;
            return Task.FromResult<DiplomaDetailsDto?>(null);
        }
    }
}
