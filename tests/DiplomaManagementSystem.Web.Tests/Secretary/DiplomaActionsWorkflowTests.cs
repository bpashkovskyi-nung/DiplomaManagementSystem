using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Secretary.Controllers;
using DiplomaManagementSystem.Web.Secretary;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class DiplomaActionsWorkflowTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(5, true)]
    public async Task Action_AccessibleSession_PassesRequestAndReportsOutcome(int action, bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        Guid person = Guid.NewGuid();
        DateOnly date = new(2026, 12, 18);
        ISecretaryDiplomaActionService service = DispatchProxy.Create<ISecretaryDiplomaActionService, ActionProxy>();
        ActionProxy proxy = (ActionProxy)(object)service;
        proxy.Actor = actor;
        proxy.Session = session;
        proxy.Expected = action switch
        {
            0 => new AssignReviewerDto(diploma, person),
            1 => new AdmitDiplomaDto(diploma),
            2 => new ConfirmDefenceDateDto(diploma, date),
            3 => new OverrideSupervisorDto(diploma, person, "reason"),
            4 => new AddCommentDto(diploma, "comment"),
            _ => new OverrideAdmissionStepDto(diploma, AdmissionStep.FormattingReview, CheckpointOutcome.NotApproved, "reason"),
        };
        proxy.Method = new[] { "AssignReviewerAsync", "AdmitAsync", "ConfirmDefenceDateAsync", "OverrideSupervisorAsync",
            "AddCommentAsync", "OverrideAdmissionStepAsync" }[action];
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
        };
        DiplomasController controller = new(new SelectedSession(session), new AllowedAccess(), null!, null!, service,
            new InlineValidator<AssignReviewerDto>(), new InlineValidator<AdmitDiplomaDto>(),
            new InlineValidator<ConfirmDefenceDateDto>(), new InlineValidator<OverrideSupervisorDto>(),
            new InlineValidator<AddCommentDto>(), new InlineValidator<OverrideAdmissionStepDto>(), null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };

        IActionResult result = action switch
        {
            0 => await controller.AssignReviewer(new() { DiplomaId = diploma, ReviewerId = person }, CancellationToken.None),
            1 => await controller.Admit(new() { DiplomaId = diploma }, CancellationToken.None),
            2 => await controller.ConfirmDefenceDate(new() { DiplomaId = diploma, DefenceDate = date }, CancellationToken.None),
            3 => await controller.OverrideSupervisor(new() { DiplomaId = diploma, SupervisorId = person, Reason = "reason" }, CancellationToken.None),
            4 => await controller.AddComment(new() { DiplomaId = diploma, Body = "comment" }, CancellationToken.None),
            _ => await controller.OverrideAdmissionStep(new()
            {
                DiplomaId = diploma,
                Step = AdmissionStep.FormattingReview,
                Outcome = CheckpointOutcome.NotApproved,
                Comment = "reason",
            }, CancellationToken.None),
        };

        RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(DiplomasController.Details), redirect.ActionName);
        Assert.Equal(diploma, redirect.RouteValues!["id"]);
        Assert.True(proxy.Called);
        string[] messages = ["Рецензента призначено.", "Студента допущено до захисту.", "Дату захисту підтверджено.",
            "Керівника змінено.", "Коментар додано.", "Крок допуску оновлено."];
        Assert.Equal(fails ? "denied" : messages[action], controller.TempData[fails ? "Error" : "Success"]);
    }

    public class ActionProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Session { get; set; }
        public object Expected { get; set; } = null!;
        public string Method { get; set; } = string.Empty;
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Method, method!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Equal(Session, args[1]);
            Assert.Equal(Expected, args[2]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    private sealed class SelectedSession(Guid id) : ISecretarySessionService
    {
        public Guid? GetSelectedSessionId(HttpContext httpContext) => id;
        public Task SetSelectedSessionAsync(HttpContext httpContext, Guid userId, Guid defenceSessionId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class AllowedAccess : ISecretaryAccessService
    {
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId,
            CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SecretarySessionOptionDto>>([]);
    }
}
