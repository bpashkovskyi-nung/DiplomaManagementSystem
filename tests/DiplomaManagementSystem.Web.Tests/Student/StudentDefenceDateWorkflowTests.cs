using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Student.Controllers;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Student;

public sealed class StudentDefenceDateWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestDefenceDate_ValidRequest_ReportsServiceOutcome(bool fails)
    {
        Guid actor = Guid.NewGuid();
        RequestDefenceDateDto request = new(Guid.NewGuid(), Guid.NewGuid());
        IDefenceDateRequestService service = DispatchProxy.Create<IDefenceDateRequestService, DateProxy>();
        DateProxy proxy = (DateProxy)(object)service;
        proxy.Actor = actor;
        proxy.Request = request;
        proxy.Fail = fails;
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
        };
        DiplomaController controller = new(null!, service, null!, null!, new InlineValidator<RequestDefenceDateDto>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.RequestDefenceDate(request, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(DiplomaController.Index), result.ActionName);
        Assert.Equal(fails ? "denied" : "Побажання щодо дати захисту надіслано.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class DateProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public RequestDefenceDateDto? Request { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDefenceDateRequestService.RequestAsStudentAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Same(Request, args[1]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }
}
