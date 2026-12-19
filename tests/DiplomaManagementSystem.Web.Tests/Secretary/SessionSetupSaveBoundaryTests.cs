using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Secretary.Controllers;
using DiplomaManagementSystem.Web.Secretary;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class SessionSetupSaveBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveDefenceDates_ServiceOutcome_MapsDatesAndFeedback(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        ISecretarySessionService sessions = DispatchProxy.Create<ISecretarySessionService, SetupProxy>();
        ISecretaryAccessService access = DispatchProxy.Create<ISecretaryAccessService, SetupProxy>();
        ISessionSetupService setup = DispatchProxy.Create<ISessionSetupService, SetupProxy>();
        foreach (SetupProxy proxy in new[] { (SetupProxy)(object)sessions, (SetupProxy)(object)access, (SetupProxy)(object)setup })
        {
            proxy.Actor = actor;
            proxy.Session = session;
            proxy.Fail = fails;
        }

        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test"))
        };
        SessionSetupController controller = new(sessions, access, setup, null!, new InlineValidator<SaveDefenceDatesDto>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider())
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.SaveDefenceDates([null, new DateOnly(2026, 6, 15)], CancellationToken.None));

        Assert.Equal("Index", result.ActionName);
        Assert.True(((SetupProxy)(object)setup).Saved);
        Assert.NotNull(controller.TempData[fails ? "Error" : "Success"]);
    }

    public class SetupProxy : DispatchProxy
    {
        public Guid Actor { get; set; }

        public Guid Session { get; set; }

        public bool Fail { get; set; }

        public bool Saved { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case nameof(ISecretarySessionService.GetSelectedSessionId):
                    return Session;
                case nameof(ISecretaryAccessService.CanAccessSessionAsync):
                    Assert.Equal(Actor, args![0]);
                    Assert.Equal(Session, args[1]);
                    return Task.FromResult(true);
                case nameof(ISessionSetupService.SaveDefenceDatesAsync):
                    Assert.Equal(Session, args![0]);
                    SaveDefenceDatesDto request = Assert.IsType<SaveDefenceDatesDto>(args[1]);
                    Assert.Equal(new DateOnly(2026, 6, 15), Assert.Single(request.Dates));
                    Saved = true;
                    return Fail ? Task.FromException(new DomainException("in use")) : Task.CompletedTask;
                default:
                    throw new NotSupportedException(method.Name);
            }
        }
    }
}
