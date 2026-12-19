using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Student.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class SupervisorActionBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectTopic_ServiceOutcome_RedirectsToReviews(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid version = Guid.NewGuid();
        ISupervisorWorkflowService service = DispatchProxy.Create<ISupervisorWorkflowService, TopicRejectionProxy>();
        TopicRejectionProxy proxy = (TopicRejectionProxy)(object)service;
        proxy.Actor = actor;
        proxy.Version = version;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "Test")),
        };
        SupervisorController controller = new(service, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, new InlineValidator<ReviewTopicDto>(), null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.RejectTopic(
            new DiplomaManagementSystem.Web.Areas.Employee.Models.ReviewTopicViewModel { VersionId = version }, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(SupervisorController.TopicReviews), result.ActionName);
        Assert.Equal(fails ? "denied" : "Тему відхилено.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class TopicRejectionProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Version { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(ISupervisorWorkflowService.RejectTopicAsync), targetMethod!.Name);
            Assert.Equal(Actor, args![0]);
            ReviewTopicDto dto = Assert.IsType<ReviewTopicDto>(args[1]);
            Assert.Equal(Version, dto.VersionId);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApproveTopic_ServiceOutcome_RedirectsToReviews(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid version = Guid.NewGuid();
        ISupervisorWorkflowService service = DispatchProxy.Create<ISupervisorWorkflowService, ApprovalProxy>();
        ApprovalProxy proxy = (ApprovalProxy)(object)service;
        proxy.Actor = actor;
        proxy.Version = version;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "Test")),
        };
        SupervisorController controller = new(service, null!, null!, null!, null!, null!, null!, null!,
            new InlineValidator<ApproveTopicDto>(), null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.ApproveTopic(
            new DiplomaManagementSystem.Web.Areas.Employee.Models.ApproveTopicViewModel { VersionId = version, Comment = "Approved" }, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(SupervisorController.TopicReviews), result.ActionName);
        Assert.Equal(fails ? "denied" : "Тему передано на розгляд завідувачу кафедри.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class ApprovalProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Version { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(ISupervisorWorkflowService.ApproveTopicAsync), targetMethod!.Name);
            Assert.Equal(Actor, args![0]);
            ApproveTopicDto dto = Assert.IsType<ApproveTopicDto>(args[1]);
            Assert.Equal(Version, dto.VersionId);
            Assert.Equal("Approved", dto.Comment);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetProgress_ServiceOutcome_RedirectsToSelectedSession(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        SetMilestoneProgressDto request = new(Guid.NewGuid(), Guid.NewGuid(), 75);
        ISupervisorProgressService service = DispatchProxy.Create<ISupervisorProgressService, ProgressProxy>();
        ProgressProxy proxy = (ProgressProxy)(object)service;
        proxy.Actor = actor;
        proxy.Request = request;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "Test")),
        };
        SupervisorController controller = new(null!, null!, null!, service, null!, null!, null!,
            null!, null!, null!, null!, null!, new InlineValidator<SetMilestoneProgressDto>(), null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SetProgress(request, session, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(SupervisorController.Progress), result.ActionName);
        Assert.Equal(session, result.RouteValues!["sessionId"]);
        Assert.Equal(fails ? "denied" : "Прогрес оновлено.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class ProgressProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public SetMilestoneProgressDto? Request { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(ISupervisorProgressService.SetActualPercentAsync), targetMethod!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Same(Request, args[1]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reject_ServiceOutcome_RedirectsToPending(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        ISupervisorWorkflowService service = DispatchProxy.Create<ISupervisorWorkflowService, RejectProxy>();
        RejectProxy proxy = (RejectProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "Test")),
        };
        SupervisorController controller = new(service, null!, null!, null!, null!, null!, null!,
            new InlineValidator<SupervisorActionDto>(), null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Reject(
            new DiplomaManagementSystem.Web.Areas.Employee.Models.SupervisorActionViewModel { DiplomaId = diploma, Comment = "Reason" }, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(SupervisorController.PendingStudents), result.ActionName);
        Assert.Equal(fails ? "denied" : "Запит студента відхилено.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class RejectProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(ISupervisorWorkflowService.RejectStudentAsync), targetMethod!.Name);
            Assert.Equal(Actor, args![0]);
            SupervisorActionDto dto = Assert.IsType<SupervisorActionDto>(args[1]);
            Assert.Equal(Diploma, dto.DiplomaId);
            Assert.Equal("Reason", dto.Comment);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubmitTopic_ServiceOutcome_RedirectsToDetails(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        ISupervisorWorkflowService service = DispatchProxy.Create<ISupervisorWorkflowService, TopicProxy>();
        TopicProxy proxy = (TopicProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Fail = fails;
        InlineValidator<SubmitTopicForStudentDto> validator = new();
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "Test")),
        };
        SupervisorController controller = new(service, null!, null!, null!, null!, null!, null!,
            null!, null!, validator, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.SubmitTopic(new SubmitTopicViewModel { DiplomaId = diploma, Title = "Topic" }, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(SupervisorController.Details), result.ActionName);
        Assert.Equal(diploma, result.RouteValues!["id"]);
        Assert.Equal(fails ? "denied" : "Тему подано як погоджену керівником. Вона очікує затвердження завідувача кафедри.",
            controller.TempData[fails ? "Error" : "Success"]);
    }

    public class TopicProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(ISupervisorWorkflowService.SubmitTopicForStudentAsync), targetMethod!.Name);
            Assert.Equal(Actor, args![0]);
            SubmitTopicForStudentDto dto = Assert.IsType<SubmitTopicForStudentDto>(args[1]);
            Assert.Equal(Diploma, dto.DiplomaId);
            Assert.Equal("Topic", dto.Title);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Fact]
    public async Task SetProgress_InvalidRequest_RedirectsToSelectedSessionWithoutSaving()
    {
        InlineValidator<SetMilestoneProgressDto> validator = new();
        validator.RuleFor(request => request.ActualPercent).InclusiveBetween(0, 100).WithMessage("invalid");
        DefaultHttpContext context = new();
        SupervisorController controller = new(null!, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, validator, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        Guid session = Guid.NewGuid();
        SetMilestoneProgressDto request = new(Guid.NewGuid(), Guid.NewGuid(), 101);
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.SetProgress(request, session, CancellationToken.None));
        Assert.Equal(nameof(SupervisorController.Progress), result.ActionName);
        Assert.Equal(session, result.RouteValues!["sessionId"]);
        Assert.Equal("invalid", controller.TempData["Error"]);
    }

    [Fact]
    public async Task Reject_InvalidComment_RedirectsWithoutCallingWorkflow()
    {
        InlineValidator<SupervisorActionDto> validator = new();
        validator.RuleFor(request => request.Comment).NotEmpty().WithMessage("reason required");
        DefaultHttpContext context = new();
        SupervisorController controller = new(null!, null!, null!, null!, null!, null!, null!,
            validator, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Reject(new DiplomaManagementSystem.Web.Areas.Employee.Models.SupervisorActionViewModel
            {
                DiplomaId = Guid.NewGuid(),
            }, CancellationToken.None));
        Assert.Equal(nameof(SupervisorController.PendingStudents), result.ActionName);
        Assert.Equal("reason required", controller.TempData["Error"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Confirm_ServiceOutcome_RedirectsWithMessage(bool fails)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        ISupervisorWorkflowService workflow = DispatchProxy.Create<ISupervisorWorkflowService, WorkflowProxy>();
        WorkflowProxy proxy = (WorkflowProxy)(object)workflow;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Fail = fails;
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "Test")),
        };
        SupervisorController controller = new(workflow, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Confirm(diploma, CancellationToken.None));

        Assert.True(proxy.Called);
        Assert.Equal(nameof(SupervisorController.PendingStudents), result.ActionName);
        Assert.Equal(fails ? "denied" : "Студента підтверджено як керівника.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class WorkflowProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(ISupervisorWorkflowService.ConfirmStudentAsync), targetMethod!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Equal(Diploma, args[1]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }
}
