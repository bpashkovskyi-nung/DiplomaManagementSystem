using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Employee.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class DepartmentHeadControllerTests
{
    private static readonly Guid EmployeeId = Guid.NewGuid();

    [Fact]
    public async Task Students_WhenSessionsExist_SelectsFirstAndMapsOverview()
    {
        Guid sessionId = Guid.NewGuid();
        FakeWorkflowService service = new()
        {
            Sessions = [(sessionId, "Сесія 2026")],
            Students =
            [
                new DepartmentHeadStudentOverviewDto(
                    Guid.NewGuid(),
                    "Студент",
                    "КН-26-1",
                    "Керівник",
                    "Тема",
                    DiplomaLifecycleStatus.AwaitingSupervisor,
                    null),
            ],
        };

        ViewResult result = Assert.IsType<ViewResult>(await CreateController(service).Students(null, CancellationToken.None));
        DepartmentHeadStudentsViewModel model = Assert.IsType<DepartmentHeadStudentsViewModel>(result.Model);

        Assert.Equal(sessionId, model.SelectedSessionId);
        Assert.True(Assert.Single(model.Sessions).Selected);
        DepartmentHeadStudentItemViewModel item = Assert.Single(model.Items);
        Assert.Equal("Студент", item.StudentFullName);
        Assert.Equal("КН-26-1", item.StudyGroupName);
        Assert.Equal("Керівник", item.SupervisorFullName);
        Assert.Equal("Тема", item.TopicTitle);
        Assert.Equal(EmployeeId, service.LastUserId);
        Assert.Equal(sessionId, service.LastSessionId);
    }

    [Fact]
    public async Task Students_WhenNoSessions_ReturnsEmptySelection()
    {
        FakeWorkflowService service = new();

        ViewResult result = Assert.IsType<ViewResult>(await CreateController(service).Students(null, CancellationToken.None));
        DepartmentHeadStudentsViewModel model = Assert.IsType<DepartmentHeadStudentsViewModel>(result.Model);

        Assert.Null(model.SelectedSessionId);
        Assert.Empty(model.Sessions);
        Assert.Empty(model.Items);
        Assert.Null(service.LastSessionId);
    }

    [Fact]
    public async Task PendingTopics_MapsReviewRows()
    {
        Guid versionId = Guid.NewGuid();
        Guid diplomaId = Guid.NewGuid();
        FakeWorkflowService service = new()
        {
            Topics = [new TopicReviewItemDto(versionId, diplomaId, "Студент", "Керівник", "Тема", 2, DateTimeOffset.UnixEpoch)],
        };

        ViewResult result = Assert.IsType<ViewResult>(await CreateController(service).PendingTopics(CancellationToken.None));
        PendingTopicsViewModel model = Assert.IsType<PendingTopicsViewModel>(result.Model);
        TopicReviewItemViewModel item = Assert.Single(model.Items);

        Assert.Equal(versionId, item.VersionId);
        Assert.Equal(diplomaId, item.DiplomaId);
        Assert.Equal("Тема", item.Title);
        Assert.Equal(2, item.VersionNumber);
        Assert.Equal(EmployeeId, service.LastUserId);
    }

    [Fact]
    public async Task ApproveTopic_WhenValidationFails_SetsErrorWithoutCallingService()
    {
        FakeWorkflowService service = new();
        DepartmentHeadController controller = CreateController(service);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.ApproveTopic(new ApproveTopicViewModel(), CancellationToken.None));

        Assert.Equal(nameof(DepartmentHeadController.PendingTopics), result.ActionName);
        Assert.Equal("Version is required.", controller.TempData["Error"]);
        Assert.Null(service.LastApproved);
    }

    [Fact]
    public async Task ApproveTopic_WhenServiceRejects_SetsDomainError()
    {
        Guid versionId = Guid.NewGuid();
        FakeWorkflowService service = new() { ApproveError = new DomainException("Тема вже розглянута.") };
        DepartmentHeadController controller = CreateController(service);

        await controller.ApproveTopic(new ApproveTopicViewModel { VersionId = versionId, Comment = "Підстава" }, CancellationToken.None);

        Assert.Equal(EmployeeId, service.LastUserId);
        Assert.Equal(versionId, service.LastApproved!.VersionId);
        Assert.Equal("Підстава", service.LastApproved.Comment);
        Assert.Equal("Тема вже розглянута.", controller.TempData["Error"]);
    }

    [Fact]
    public async Task RejectTopic_WhenValid_SetsSuccess()
    {
        Guid versionId = Guid.NewGuid();
        FakeWorkflowService service = new();
        DepartmentHeadController controller = CreateController(service);

        await controller.RejectTopic(new ReviewTopicViewModel { VersionId = versionId, RejectionReason = "Потрібні правки" }, CancellationToken.None);

        Assert.Equal(EmployeeId, service.LastUserId);
        Assert.Equal(versionId, service.LastRejected!.VersionId);
        Assert.Equal("Потрібні правки", service.LastRejected.RejectionReason);
        Assert.Equal("Тему відхилено.", controller.TempData["Success"]);
    }

    [Fact]
    public async Task RejectTopic_WhenReasonIsMissing_SetsValidationError()
    {
        FakeWorkflowService service = new();
        DepartmentHeadController controller = CreateController(service);

        await controller.RejectTopic(new ReviewTopicViewModel { VersionId = Guid.NewGuid() }, CancellationToken.None);

        Assert.Equal("Reason is required.", controller.TempData["Error"]);
        Assert.Null(service.LastRejected);
    }

    private static DepartmentHeadController CreateController(FakeWorkflowService service)
    {
        InlineValidator<ApproveTopicDto> approveValidator = new();
        approveValidator.RuleFor(dto => dto.VersionId).NotEmpty().WithMessage("Version is required.");
        InlineValidator<ReviewTopicDto> rejectValidator = new();
        rejectValidator.RuleFor(dto => dto.VersionId).NotEmpty();
        rejectValidator.RuleFor(dto => dto.RejectionReason).NotEmpty().WithMessage("Reason is required.");
        DefaultHttpContext httpContext = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, EmployeeId.ToString())],
                "test")),
        };
        return new DepartmentHeadController(service, approveValidator, rejectValidator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new InMemoryTempDataProvider()),
        };
    }

    private sealed class FakeWorkflowService : IDepartmentHeadWorkflowService
    {
        public IReadOnlyList<(Guid SessionId, string Label)> Sessions { get; init; } = [];
        public IReadOnlyList<DepartmentHeadStudentOverviewDto> Students { get; init; } = [];
        public IReadOnlyList<TopicReviewItemDto> Topics { get; init; } = [];
        public DomainException? ApproveError { get; init; }
        public Guid? LastUserId { get; private set; }
        public Guid? LastSessionId { get; private set; }
        public ApproveTopicDto? LastApproved { get; private set; }
        public ReviewTopicDto? LastRejected { get; private set; }

        public Task<IReadOnlyList<(Guid SessionId, string Label)>> ListSessionsAsync(Guid departmentHeadId, CancellationToken cancellationToken = default)
        {
            LastUserId = departmentHeadId;
            return Task.FromResult(Sessions);
        }

        public Task<IReadOnlyList<DepartmentHeadStudentOverviewDto>> GetStudentsOverviewAsync(Guid departmentHeadId, Guid? sessionId = null, CancellationToken cancellationToken = default)
        {
            LastUserId = departmentHeadId;
            LastSessionId = sessionId;
            return Task.FromResult(Students);
        }

        public Task<IReadOnlyList<TopicReviewItemDto>> GetPendingTopicsAsync(Guid departmentHeadId, CancellationToken cancellationToken = default)
        {
            LastUserId = departmentHeadId;
            return Task.FromResult(Topics);
        }

        public Task ApproveTopicAsync(Guid departmentHeadId, ApproveTopicDto request, CancellationToken cancellationToken = default)
        {
            LastUserId = departmentHeadId;
            LastApproved = request;
            return ApproveError is null ? Task.CompletedTask : Task.FromException(ApproveError);
        }

        public Task RejectTopicAsync(Guid departmentHeadId, ReviewTopicDto request, CancellationToken cancellationToken = default)
        {
            LastUserId = departmentHeadId;
            LastRejected = request;
            return Task.CompletedTask;
        }
    }
}
