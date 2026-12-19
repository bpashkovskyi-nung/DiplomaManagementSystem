using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class SupervisorDefenceDateWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestDefenceDate_ServiceOutcome_PreservesDiplomaRedirect(bool fails)
    {
        Guid actor = Guid.NewGuid();
        RequestDefenceDateDto request = new(Guid.NewGuid(), Guid.NewGuid());
        IDefenceDateRequestService service = DispatchProxy.Create<IDefenceDateRequestService, RequestProxy>();
        RequestProxy proxy = (RequestProxy)(object)service;
        proxy.Actor = actor;
        proxy.Request = request;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
        };
        SupervisorController controller = new(null!, null!, null!, null!, service, null!, null!,
            null!, null!, null!, null!, null!, null!, new InlineValidator<RequestDefenceDateDto>())
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.RequestDefenceDate(request, CancellationToken.None));

        Assert.True(proxy.Called);
        Assert.Equal(nameof(SupervisorController.Details), result.ActionName);
        Assert.Equal(request.DiplomaId, result.RouteValues!["id"]);
        Assert.Equal(fails ? "denied" : "Побажання щодо дати захисту надіслано.",
            controller.TempData[fails ? "Error" : "Success"]);
    }

    public class RequestProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public RequestDefenceDateDto? Request { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDefenceDateRequestService.RequestAsSupervisorAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Same(Request, args[1]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }
}
