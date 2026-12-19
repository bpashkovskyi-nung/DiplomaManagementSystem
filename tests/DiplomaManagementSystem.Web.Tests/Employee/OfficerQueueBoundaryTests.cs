using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Employee.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class OfficerQueueBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Pending_UsesAssignedOfficerQueue(bool antiPlagiarism)
    {
        Guid actor = Guid.NewGuid();
        IAdmissionReviewService service = DispatchProxy.Create<IAdmissionReviewService, QueueProxy>();
        QueueProxy proxy = (QueueProxy)(object)service;
        proxy.Actor = actor;
        proxy.AntiPlagiarism = antiPlagiarism;
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test"))
        };
        IActionResult result;
        if (antiPlagiarism)
        {
            AntiPlagiarismController controller = new(service, new InlineValidator<CompleteCheckpointDto>())
            {
                ControllerContext = new ControllerContext { HttpContext = http }
            };
            result = await controller.Pending(CancellationToken.None);
        }
        else
        {
            FormattingReviewController controller = new(service, new InlineValidator<CompleteCheckpointDto>())
            {
                ControllerContext = new ControllerContext { HttpContext = http }
            };
            result = await controller.Pending(CancellationToken.None);
        }

        PendingCheckpointsViewModel model = Assert.IsType<PendingCheckpointsViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Empty(model.Items);
        Assert.True(proxy.Called);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Complete_InvalidRequest_RedirectsWithoutCallingService(bool antiPlagiarism)
    {
        InlineValidator<CompleteCheckpointDto> validator = new();
        validator.RuleFor(dto => dto.DiplomaId).NotEmpty().WithMessage("Required");
        DefaultHttpContext http = new();
        Controller controller = antiPlagiarism
            ? new AntiPlagiarismController(null!, validator)
            : new FormattingReviewController(null!, validator);
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, new InMemoryTempDataProvider());
        CompleteCheckpointViewModel model = new();

        IActionResult result = antiPlagiarism
            ? await ((AntiPlagiarismController)controller).Complete(model, CancellationToken.None)
            : await ((FormattingReviewController)controller).Complete(model, CancellationToken.None);

        Assert.Equal("Pending", Assert.IsType<RedirectToActionResult>(result).ActionName);
        Assert.Equal("Required", controller.TempData["Error"]);
    }

    public class QueueProxy : DispatchProxy
    {
        public Guid Actor { get; set; }

        public bool AntiPlagiarism { get; set; }

        public bool Called { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(AntiPlagiarism
                ? nameof(IAdmissionReviewService.GetAntiPlagiarismPendingAsync)
                : nameof(IAdmissionReviewService.GetFormattingReviewPendingAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            Called = true;
            return Task.FromResult<IReadOnlyList<PendingCheckpointItemDto>>([]);
        }
    }
}
