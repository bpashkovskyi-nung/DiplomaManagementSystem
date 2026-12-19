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

public sealed class StudentActionValidationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadWork_ServiceOutcome_RedirectsWithMessage(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IStudentDiplomaService service = DispatchProxy.Create<IStudentDiplomaService, UploadProxy>();
        UploadProxy proxy = (UploadProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "Test")),
        };
        DiplomaController controller = new(service, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        using MemoryStream stream = new([1, 2, 3]);
        FormFile file = new(stream, 0, 3, "WorkFile", "work.pdf")
        {
            Headers = new HeaderDictionary { ["Content-Type"] = "application/pdf" },
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.UploadWork(
            new UploadWorkViewModel { DiplomaId = diploma, WorkFile = file }, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(DiplomaController.Index), result.ActionName);
        Assert.Equal(fails ? "denied" : "Файл роботи завантажено.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class UploadProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(IStudentDiplomaService.UploadWorkAsync), targetMethod!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Equal(Diploma, args[1]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Fact]
    public async Task SubmitTopic_InvalidTitle_ReturnsFormWithFieldError()
    {
        InlineValidator<SubmitTopicDto> validator = new();
        validator.RuleFor(request => request.Title).NotEmpty().WithMessage("Вкажіть тему.");
        DiplomaController controller = new(null!, null!, null!, validator, null!);
        SubmitTopicViewModel model = new() { DiplomaId = Guid.NewGuid() };

        ViewResult result = Assert.IsType<ViewResult>(await controller.SubmitTopic(model, CancellationToken.None));
        Assert.Same(model, result.Model);
        Assert.Contains(controller.ModelState.Values.SelectMany(value => value.Errors), error => error.ErrorMessage == "Вкажіть тему.");
    }

    [Fact]
    public async Task UploadWork_MissingFile_RedirectsWithoutCallingService()
    {
        DefaultHttpContext context = new();
        DiplomaController controller = new(null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.UploadWork(new UploadWorkViewModel(), CancellationToken.None));
        Assert.Equal(nameof(DiplomaController.Index), result.ActionName);
        Assert.Equal("Оберіть файл роботи (PDF, DOCX або ODT).", controller.TempData["Error"]);
    }

    [Fact]
    public async Task SelectSupervisor_InvalidSelection_RedirectsWithoutCallingService()
    {
        InlineValidator<SelectSupervisorDto> validator = new();
        validator.RuleFor(request => request.SupervisorId).NotEqual(Guid.Empty).WithMessage("Оберіть керівника.");
        DefaultHttpContext context = new();
        DiplomaController controller = new(null!, null!, validator, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.SelectSupervisor(new SelectSupervisorViewModel { DiplomaId = Guid.NewGuid() }, CancellationToken.None));
        Assert.Equal(nameof(DiplomaController.Index), result.ActionName);
        Assert.Equal("Оберіть керівника.", controller.TempData["Error"]);
    }
}
