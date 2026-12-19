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

public sealed class ReviewerCompletionWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Complete_ValidReview_MapsActorAndReportsOutcome(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IAdmissionReviewService service = DispatchProxy.Create<IAdmissionReviewService, ReviewProxy>();
        ReviewProxy proxy = (ReviewProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Fail = fails;
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
        };
        ReviewerController controller = new(service, null!, new InlineValidator<CompleteCheckpointDto>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider()),
        };
        CompleteCheckpointViewModel model = new() { DiplomaId = diploma, Outcome = CheckpointOutcome.Approved, Comment = "review" };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Complete(model, CancellationToken.None));

        Assert.True(proxy.Called);
        Assert.False(model.RequiresDocumentFile);
        Assert.Equal(nameof(ReviewerController.Assignments), result.ActionName);
        Assert.Equal(fails ? "denied" : "Рецензію зафіксовано.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class ReviewProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IAdmissionReviewService.CompleteExternalReviewAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Equal(new CompleteCheckpointDto(Diploma, CheckpointOutcome.Approved, "review"), args[1]);
            Assert.Null(args[2]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }
}
