using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Student.Contracts;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Student.Controllers;
using DiplomaManagementSystem.Web.Areas.Student.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Student;

public sealed class StudentDiplomaWorkflowTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task DeclareWorkReady_DiplomaAndServiceOutcome_ReportsResult(bool hasDiploma, bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IStudentDiplomaService service = DispatchProxy.Create<IStudentDiplomaService, StudentProxy>();
        StudentProxy proxy = (StudentProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.HasDiploma = hasDiploma;
        proxy.Fail = fails;
        DefaultHttpContext context = Context(actor);
        DiplomaController controller = new(service, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.DeclareWorkReady(CancellationToken.None));

        Assert.Equal(nameof(DiplomaController.Index), result.ActionName);
        Assert.Equal(hasDiploma, proxy.Called);
        if (hasDiploma)
        {
            Assert.Equal(fails ? "denied" : "Роботу передано на перевірки. Контрольні точки розпочато.",
                controller.TempData[fails ? "Error" : "Success"]);
        }
        else
        {
            Assert.Empty(controller.TempData);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubmitTopic_ValidRequest_RefreshesOnSuccessOrShowsDomainError(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IStudentDiplomaService service = DispatchProxy.Create<IStudentDiplomaService, StudentProxy>();
        StudentProxy proxy = (StudentProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.HasDiploma = true;
        proxy.Fail = fails;
        DefaultHttpContext context = Context(actor);
        DiplomaController controller = new(service, null!, null!, new InlineValidator<SubmitTopicDto>(), null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        SubmitTopicViewModel model = new() { DiplomaId = diploma, Title = "Topic" };

        IActionResult result = await controller.SubmitTopic(model, CancellationToken.None);

        Assert.True(proxy.Called);
        if (fails)
        {
            Assert.Same(model, Assert.IsType<ViewResult>(result).Model);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "denied");
            Assert.Equal(0, proxy.Reads);
        }
        else
        {
            Assert.Equal(nameof(DiplomaController.Index), Assert.IsType<RedirectToActionResult>(result).ActionName);
            Assert.Equal(1, proxy.Reads);
            Assert.Equal("Тему роботи подано на розгляд.", controller.TempData["Success"]);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SelectSupervisor_ValidRequest_ReportsServiceOutcome(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        IStudentDiplomaService service = DispatchProxy.Create<IStudentDiplomaService, StudentProxy>();
        StudentProxy proxy = (StudentProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Supervisor = supervisor;
        proxy.Fail = fails;
        DefaultHttpContext context = Context(actor);
        DiplomaController controller = new(service, null!, new InlineValidator<SelectSupervisorDto>(), null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SelectSupervisor(
            new SelectSupervisorViewModel { DiplomaId = diploma, SupervisorId = supervisor }, CancellationToken.None));

        Assert.True(proxy.Called);
        Assert.Equal(nameof(DiplomaController.Index), result.ActionName);
        Assert.Equal(fails ? "denied" : "Запит на керівника надіслано.", controller.TempData[fails ? "Error" : "Success"]);
    }

    private static DefaultHttpContext Context(Guid actor) => new()
    {
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
    };

    public class StudentProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public Guid Supervisor { get; set; }
        public bool HasDiploma { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }
        public int Reads { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Actor, args![0]);
            if (method!.Name == nameof(IStudentDiplomaService.GetMyDiplomaAsync))
            {
                Reads++;
                MyDiplomaDto dto = new(
                    new(HasDiploma ? Diploma : null, HasDiploma, null, null),
                    new(null, null, null, null, null), null, new([], [], []), null, null, null, []);
                return Task.FromResult(dto);
            }

            switch (method.Name)
            {
                case nameof(IStudentDiplomaService.DeclareWorkReadyAsync):
                    Assert.Equal(Diploma, args[1]);
                    break;
                case nameof(IStudentDiplomaService.SubmitTopicAsync):
                    Assert.Equal(new SubmitTopicDto(Diploma, "Topic"), args[1]);
                    break;
                case nameof(IStudentDiplomaService.SelectSupervisorAsync):
                    Assert.Equal(new SelectSupervisorDto(Diploma, Supervisor), args[1]);
                    break;
                default:
                    throw new NotSupportedException(method.Name);
            }
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }
}
