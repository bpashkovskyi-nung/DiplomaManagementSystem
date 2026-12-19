using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Employee.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class SupervisorCheckpointWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteCheckpoint_ServiceOutcome_DoesNotRequireDocument(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IAdmissionReviewService service = DispatchProxy.Create<IAdmissionReviewService, ReviewProxy>();
        ReviewProxy proxy = (ReviewProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
        };
        SupervisorController controller = new(null!, null!, null!, null!, null!, null!, service,
            null!, null!, null!, null!, new InlineValidator<CompleteCheckpointDto>(), null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        CompleteCheckpointViewModel model = new()
        {
            DiplomaId = diploma,
            Outcome = CheckpointOutcome.Approved,
            Comment = "Checked",
            RequiresDocumentFile = true,
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.CompleteCheckpoint(model, CancellationToken.None));

        Assert.True(proxy.Called);
        Assert.False(model.RequiresDocumentFile);
        Assert.Equal(nameof(SupervisorController.Checkpoints), result.ActionName);
        Assert.Equal(fails ? "denied" : "Відгук надіслано.", controller.TempData[fails ? "Error" : "Success"]);
    }

    [Fact]
    public async Task CompleteCheckpoint_InvalidOutcome_DoesNotCallService()
    {
        InlineValidator<CompleteCheckpointDto> validator = new();
        validator.RuleFor(request => request.Comment).NotEmpty().WithMessage("comment required");
        DefaultHttpContext context = new();
        SupervisorController controller = new(null!, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, validator, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.CompleteCheckpoint(new CompleteCheckpointViewModel { DiplomaId = Guid.NewGuid() }, CancellationToken.None));

        Assert.Equal(nameof(SupervisorController.Checkpoints), result.ActionName);
        Assert.Equal("comment required", controller.TempData["Error"]);
    }

    public class ReviewProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IAdmissionReviewService.CompleteSupervisorFeedbackAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            CompleteCheckpointDto dto = Assert.IsType<CompleteCheckpointDto>(args[1]);
            Assert.Equal(Diploma, dto.DiplomaId);
            Assert.Equal(CheckpointOutcome.Approved, dto.Outcome);
            Assert.Equal("Checked", dto.Comment);
            Assert.Null(args[2]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }
}
