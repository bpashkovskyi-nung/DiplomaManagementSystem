using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Student.Contracts;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Web.Areas.Student.Controllers;
using DiplomaManagementSystem.Web.Areas.Student.Models;
using DiplomaManagementSystem.Web.Tests.Mapping;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Student;

public sealed class StudentTopicBoundaryTests
{
    [Fact]
    public async Task SubmitTopicGet_NoDiploma_RedirectsToIndex()
    {
        Guid actor = Guid.NewGuid();
        IStudentDiplomaService service = DispatchProxy.Create<IStudentDiplomaService, StudentProxy>();
        ((StudentProxy)(object)service).Actor = actor;
        DiplomaController controller = new(service, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test"))
                }
            }
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SubmitTopic(CancellationToken.None));
        Assert.Equal("Index", result.ActionName);
    }

    [Fact]
    public async Task SubmitTopicPost_Invalid_ReturnsFormWithValidationErrors()
    {
        InlineValidator<SubmitTopicDto> validator = new();
        validator.RuleFor(dto => dto.Title).NotEmpty().WithMessage("Required");
        DiplomaController controller = new(null!, null!, null!, validator, null!);
        SubmitTopicViewModel model = new() { Title = string.Empty };

        ViewResult result = Assert.IsType<ViewResult>(await controller.SubmitTopic(model, CancellationToken.None));
        Assert.Same(model, result.Model);
        Assert.Contains(controller.ModelState.Values.SelectMany(value => value.Errors), error => error.ErrorMessage == "Required");
    }

    public class StudentProxy : DispatchProxy
    {
        public Guid Actor { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IStudentDiplomaService.GetMyDiplomaAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            return Task.FromResult(MapperTestFixtures.CreateEmptyMyDiplomaDto());
        }
    }
}
