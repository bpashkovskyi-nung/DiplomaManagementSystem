using System.Security.Claims;

using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class SessionProgressControllerTests
{
    [Fact]
    public void Index_RedirectsToDiplomaListForSession()
    {
        Guid sessionId = Guid.NewGuid();

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            CreateController(new FakeSessionService(), new FakeDiplomaListService(), new FakeDepartmentDiplomaReadService())
                .Index(sessionId));

        Assert.Equal(nameof(SessionProgressController.Diplomas), result.ActionName);
        Assert.Equal(sessionId, result.RouteValues!["defenceSessionId"]);
    }

    [Fact]
    public async Task Diplomas_WhenSessionDoesNotExist_ReturnsNotFoundWithoutQueryingList()
    {
        FakeDiplomaListService listService = new();
        SessionProgressController controller = CreateController(new FakeSessionService(), listService, new FakeDepartmentDiplomaReadService());

        IActionResult result = await controller.Diplomas(Guid.NewGuid(), null, null, null, null, null, null, null, null, null, null, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
        Assert.False(listService.Called);
    }

    [Fact]
    public async Task Diplomas_WhenListIsUnavailable_ReturnsNotFound()
    {
        Guid sessionId = Guid.NewGuid();
        FakeDiplomaListService listService = new() { ReturnNull = true };
        SessionProgressController controller = CreateController(
            new FakeSessionService { Session = new(sessionId, 2026, DefenceSessionType.Bachelor, 1) },
            listService,
            new FakeDepartmentDiplomaReadService());

        IActionResult result = await controller.Diplomas(sessionId, null, null, null, null, null, null, null, null, null, null, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
        Assert.True(listService.Called);
    }

    [Fact]
    public async Task Diplomas_WithSessionAndPage_ReturnsMappedEmptyList()
    {
        Guid sessionId = Guid.NewGuid();
        FakeDiplomaListService listService = new()
        {
            Page = new(sessionId, DefenceSessionType.Bachelor, [], new(null, null, null, null, null, "name"), []),
        };
        SessionProgressController controller = CreateController(
            new FakeSessionService { Session = new(sessionId, 2026, DefenceSessionType.Bachelor, 1) },
            listService,
            new FakeDepartmentDiplomaReadService());

        ViewResult result = Assert.IsType<ViewResult>(
            await controller.Diplomas(sessionId, DiplomaLifecycleStatus.TopicApproved, AdmissionStep.SupervisorFeedback,
                SupervisorAssignmentStatus.Confirmed, true, TopicVersionStatus.Approved, ReviewAssignmentStatus.Assigned,
                true, false, Guid.NewGuid(), "name", CancellationToken.None));
        AdminSessionDiplomasViewModel model = Assert.IsType<AdminSessionDiplomasViewModel>(result.Model);

        Assert.Equal(sessionId, model.DefenceSessionId);
        Assert.Contains("2026", model.SessionLabel, StringComparison.Ordinal);
        Assert.Empty(model.List.Items);
        Assert.True(listService.LastFilter!.HasSupervisorId);
        Assert.Equal("name", listService.LastFilter.Search);
    }

    [Fact]
    public async Task Details_WithoutValidUserClaim_ReturnsChallenge()
    {
        IActionResult result = await CreateController(
            new FakeSessionService(), new FakeDiplomaListService(), new FakeDepartmentDiplomaReadService())
            .Details(Guid.NewGuid());

        Assert.IsType<ChallengeResult>(result);
    }

    [Fact]
    public async Task Details_WhenDiplomaIsNotVisible_ReturnsNotFound()
    {
        SessionProgressController controller = CreateController(
            new FakeSessionService(), new FakeDiplomaListService(), new FakeDepartmentDiplomaReadService());
        controller.ControllerContext.HttpContext.User = User(Guid.NewGuid().ToString());

        IActionResult result = await controller.Details(Guid.NewGuid());

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Details_WhenSessionLabelCannotBeLoaded_ReturnsNotFound()
    {
        Guid sessionId = Guid.NewGuid();
        FakeDepartmentDiplomaReadService readService = new()
        {
            Timeline = new DepartmentDiplomaTimelineDto(
                Guid.NewGuid(), sessionId, "Student", "student@example.invalid", "Group", "", [],
                new StudentWorkflowProgressDto([], 0, 0, 0, null)),
        };
        SessionProgressController controller = CreateController(
            new FakeSessionService(), new FakeDiplomaListService(), readService);
        controller.ControllerContext.HttpContext.User = User(Guid.NewGuid().ToString());

        IActionResult result = await controller.Details(Guid.NewGuid());

        Assert.IsType<NotFoundResult>(result);
    }

    private static SessionProgressController CreateController(
        FakeSessionService sessionService,
        FakeDiplomaListService listService,
        FakeDepartmentDiplomaReadService readService) =>
        new(sessionService, listService, readService)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    private static ClaimsPrincipal User(string id) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, id)], "test"));

    private sealed class FakeSessionService : IDefenceSessionService
    {
        public DefenceSessionFormDto? Session { get; init; }
        public Task<IReadOnlyList<DefenceSessionListItemDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DefenceSessionListItemDto>>([]);
        public Task<DefenceSessionDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DefenceSessionDetailsDto?>(null);
        public Task<DefenceSessionFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Session);
        public Task<Guid> CreateAsync(DefenceSessionFormDto form, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.NewGuid());
        public Task UpdateAsync(Guid id, DefenceSessionFormDto form, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ArchiveAsync(Guid id, Guid performedById, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeDiplomaListService : ISecretaryDiplomaListService
    {
        public DiplomaListPageDto? Page { get; init; }
        public bool ReturnNull { get; init; }
        public bool Called { get; private set; }
        public DiplomaListFilterDto? LastFilter { get; private set; }
        public Task<DiplomaListPageDto?> GetListAsync(Guid sessionId, DiplomaListFilterDto filter, CancellationToken cancellationToken = default)
        {
            Called = true;
            LastFilter = filter;
            return Task.FromResult(ReturnNull ? null : Page ?? new(sessionId, DefenceSessionType.Bachelor, [], filter, []));
        }
    }

    private sealed class FakeDepartmentDiplomaReadService : IDepartmentDiplomaReadService
    {
        public DepartmentDiplomaTimelineDto? Timeline { get; init; }
        public Task<DepartmentDiplomaTimelineDto?> GetTimelineAsync(Guid employeeId, Guid diplomaId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Timeline);
    }
}
