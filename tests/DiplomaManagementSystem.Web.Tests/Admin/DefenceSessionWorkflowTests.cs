using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class DefenceSessionWorkflowTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Form_ServiceOutcome_MapsRequestAndReturnsExpectedResult(bool edit, bool fails)
    {
        Guid id = Guid.NewGuid();
        IDefenceSessionService service = DispatchProxy.Create<IDefenceSessionService, SessionProxy>();
        SessionProxy proxy = (SessionProxy)(object)service;
        proxy.Id = id;
        proxy.Fail = fails;
        DefenceSessionsController controller = new(service, new InlineValidator<DefenceSessionFormDto>());
        DefenceSessionFormViewModel model = new() { Year = 2026, Type = DefenceSessionType.Bachelor, Semester = 2 };

        IActionResult result = edit
            ? await controller.Edit(id, model, CancellationToken.None)
            : await controller.Create(model, CancellationToken.None);

        Assert.True(proxy.Called);
        Assert.Equal(edit ? id : null, model.Id);
        if (fails)
        {
            ViewResult view = Assert.IsType<ViewResult>(result);
            Assert.Same(model, view.Model);
            Assert.Equal("Form", view.ViewName);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "denied");
        }
        else
        {
            RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal(edit ? nameof(DefenceSessionsController.Details) : "Index", redirect.ActionName);
            Assert.Equal(edit ? null : "Home", redirect.ControllerName);
            if (edit)
            {
                Assert.Equal(id, redirect.RouteValues!["id"]);
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Archive_IdentityAndServiceOutcome_EnforcesIdentityAndReportsResult(bool authenticated, bool fails)
    {
        Guid id = Guid.NewGuid();
        Guid actor = Guid.NewGuid();
        IDefenceSessionService service = DispatchProxy.Create<IDefenceSessionService, SessionProxy>();
        SessionProxy proxy = (SessionProxy)(object)service;
        proxy.Id = id;
        proxy.Actor = actor;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                authenticated ? [new Claim(ClaimTypes.NameIdentifier, actor.ToString())] : [], "test")),
        };
        DefenceSessionsController controller = new(service, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };

        IActionResult result = await controller.Archive(id, CancellationToken.None);

        Assert.Equal(authenticated, proxy.Called);
        if (!authenticated)
        {
            Assert.IsType<ChallengeResult>(result);
            return;
        }
        RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(DefenceSessionsController.Details), redirect.ActionName);
        Assert.Equal(id, redirect.RouteValues!["id"]);
        Assert.Equal(fails ? "denied" : "Сесію заархівовано.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class SessionProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public Guid Actor { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Called = true;
            switch (method!.Name)
            {
                case nameof(IDefenceSessionService.CreateAsync):
                    Assert.Equal(new DefenceSessionFormDto(null, 2026, DefenceSessionType.Bachelor, 2), args![0]);
                    return Fail ? Task.FromException<Guid>(new DomainException("denied")) : Task.FromResult(Id);
                case nameof(IDefenceSessionService.UpdateAsync):
                    Assert.Equal(Id, args![0]);
                    Assert.Equal(new DefenceSessionFormDto(Id, 2026, DefenceSessionType.Bachelor, 2), args[1]);
                    break;
                case nameof(IDefenceSessionService.ArchiveAsync):
                    Assert.Equal(Id, args![0]);
                    Assert.Equal(Actor, args[1]);
                    break;
                default:
                    throw new NotSupportedException(method.Name);
            }
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }
}
