using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Secretary.Controllers;
using DiplomaManagementSystem.Web.Areas.Secretary.Models;
using DiplomaManagementSystem.Web.Secretary;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class DiplomaActionValidationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Assignment_ServiceOutcome_RoutesToDetails(bool overrideSupervisor, bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        Guid employee = Guid.NewGuid();
        ISecretaryDiplomaActionService service = DispatchProxy.Create<ISecretaryDiplomaActionService, AssignmentProxy>();
        AssignmentProxy proxy = (AssignmentProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Employee = employee;
        proxy.Override = overrideSupervisor;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "Test")),
        };
        DiplomasController controller = new(new Session(), new Access(), null!, null!, service,
            new InlineValidator<AssignReviewerDto>(), null!, null!, new InlineValidator<OverrideSupervisorDto>(), null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        IActionResult action = overrideSupervisor
            ? await controller.OverrideSupervisor(new OverrideSupervisorViewModel { DiplomaId = diploma, SupervisorId = employee, Reason = "Reason" }, CancellationToken.None)
            : await controller.AssignReviewer(new AssignReviewerViewModel { DiplomaId = diploma, ReviewerId = employee }, CancellationToken.None);
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(action);
        Assert.True(proxy.Called);
        Assert.Equal(nameof(DiplomasController.Details), result.ActionName);
        Assert.Equal(diploma, result.RouteValues!["id"]);
        Assert.Equal(fails ? "denied" : overrideSupervisor ? "Керівника змінено." : "Рецензента призначено.",
            controller.TempData[fails ? "Error" : "Success"]);
    }

    public class AssignmentProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public Guid Employee { get; set; }
        public bool Override { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(Override ? nameof(ISecretaryDiplomaActionService.OverrideSupervisorAsync) : nameof(ISecretaryDiplomaActionService.AssignReviewerAsync), targetMethod!.Name);
            Assert.Equal(Actor, args![0]);
            if (Override)
            {
                OverrideSupervisorDto dto = Assert.IsType<OverrideSupervisorDto>(args[2]);
                Assert.Equal(Diploma, dto.DiplomaId);
                Assert.Equal(Employee, dto.SupervisorId);
                Assert.Equal("Reason", dto.Reason);
            }
            else
            {
                AssignReviewerDto dto = Assert.IsType<AssignReviewerDto>(args[2]);
                Assert.Equal(Diploma, dto.DiplomaId);
                Assert.Equal(Employee, dto.ReviewerId);
            }
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddComment_ServiceOutcome_RedirectsWithMessage(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        ISecretaryDiplomaActionService service = DispatchProxy.Create<ISecretaryDiplomaActionService, CommentProxy>();
        CommentProxy proxy = (CommentProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "Test")),
        };
        DiplomasController controller = new(new Session(), new Access(), null!, null!, service, null!, null!,
            null!, null!, new InlineValidator<AddCommentDto>(), null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.AddComment(new AddCommentViewModel { DiplomaId = diploma, Body = "Comment" }, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(DiplomasController.Details), result.ActionName);
        Assert.Equal(diploma, result.RouteValues!["id"]);
        Assert.Equal(fails ? "denied" : "Коментар додано.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class CommentProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(ISecretaryDiplomaActionService.AddCommentAsync), targetMethod!.Name);
            Assert.Equal(Actor, args![0]);
            AddCommentDto dto = Assert.IsType<AddCommentDto>(args[2]);
            Assert.Equal(Diploma, dto.DiplomaId);
            Assert.Equal("Comment", dto.Body);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Admit_ServiceOutcome_RedirectsWithMessage(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        ISecretaryDiplomaActionService service = DispatchProxy.Create<ISecretaryDiplomaActionService, AdmissionProxy>();
        AdmissionProxy proxy = (AdmissionProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Fail = fails;
        InlineValidator<AdmitDiplomaDto> validator = new();
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "Test")),
        };
        DiplomasController controller = new(new Session(), new Access(), null!, null!, service, null!, validator,
            null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Admit(new AdmitDiplomaViewModel { DiplomaId = diploma }, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(DiplomasController.Details), result.ActionName);
        Assert.Equal(diploma, result.RouteValues!["id"]);
        Assert.Equal(fails ? "denied" : "Студента допущено до захисту.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class AdmissionProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(ISecretaryDiplomaActionService.AdmitAsync), targetMethod!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Equal(Diploma, Assert.IsType<AdmitDiplomaDto>(args[2]).DiplomaId);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Admit_InvalidDiploma_RedirectsWithoutCallingAction()
    {
        InlineValidator<AdmitDiplomaDto> validator = new();
        validator.RuleFor(request => request.DiplomaId).NotEqual(Guid.Empty).WithMessage("Оберіть роботу.");
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "Test")),
        };
        DiplomasController controller = new(new Session(), new Access(), null!, null!, null!, null!, validator,
            null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Admit(new AdmitDiplomaViewModel(), CancellationToken.None));
        Assert.Equal(nameof(DiplomasController.Details), result.ActionName);
        Assert.Equal("Оберіть роботу.", controller.TempData["Error"]);
    }

    private sealed class Session : ISecretarySessionService
    {
        public Guid? GetSelectedSessionId(HttpContext httpContext) => Guid.NewGuid();
        public Task SetSelectedSessionAsync(HttpContext httpContext, Guid userId, Guid defenceSessionId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Access : ISecretaryAccessService
    {
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId,
            CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
