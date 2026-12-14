using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Contracts;
using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class EmployeeWorkloadLimitsControllerTests
{
    [Fact]
    public async Task Index_WhenPageExists_MapsGroupsAndDefaultLimits()
    {
        Guid sessionId = Guid.NewGuid();
        Guid groupId = Guid.NewGuid();
        Guid employeeId = Guid.NewGuid();
        FakeWorkloadLimitService service = new()
        {
            Page = new EmployeeWorkloadLimitsPageDto(
                sessionId,
                "2026 — Бакалавр",
                [new EmployeeWorkloadLimitGroupDto(groupId, "КН-26-1")],
                [new EmployeeWorkloadLimitRowDto(
                    employeeId,
                    "Керівник",
                    "supervisor@example.invalid",
                    [new EmployeeWorkloadLimitCellDto(groupId, null, 3, 1, 2)])]),
        };

        ViewResult result = Assert.IsType<ViewResult>(
            await CreateController(service).Index(sessionId, CancellationToken.None));
        EmployeeWorkloadLimitsViewModel model = Assert.IsType<EmployeeWorkloadLimitsViewModel>(result.Model);

        Assert.Equal(sessionId, model.DefenceSessionId);
        Assert.Equal("2026 — Бакалавр", model.SessionLabel);
        Assert.Equal("КН-26-1", Assert.Single(model.Groups).Name);
        EmployeeWorkloadLimitCellViewModel cell = Assert.Single(Assert.Single(model.Rows).Cells);
        Assert.Equal(0, cell.MaxSupervisorStudents);
        Assert.Equal(3, cell.MaxReviewerStudents);
        Assert.Equal(1, cell.ConfirmedSupervisorCount);
        Assert.Equal(2, cell.ReviewerAssignmentCount);
    }

    [Fact]
    public async Task Index_WhenPageIsMissing_ReturnsNotFound()
    {
        NotFoundResult result = Assert.IsType<NotFoundResult>(
            await CreateController(new()).Index(Guid.NewGuid(), CancellationToken.None));

        Assert.NotNull(result);
    }

    [Fact]
    public async Task SaveAll_WhenValid_FlattensCellsAndRedirects()
    {
        Guid sessionId = Guid.NewGuid();
        Guid groupId = Guid.NewGuid();
        Guid employeeId = Guid.NewGuid();
        FakeWorkloadLimitService service = new();
        EmployeeWorkloadLimitsController controller = CreateController(service);
        EmployeeWorkloadLimitsViewModel model = PostedModel(sessionId, employeeId, groupId, 4, 5);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.SaveAll(model, CancellationToken.None));

        Assert.Equal(nameof(EmployeeWorkloadLimitsController.Index), result.ActionName);
        Assert.Equal(sessionId, result.RouteValues!["defenceSessionId"]);
        SetEmployeeWorkloadLimitsBatchDto saved = Assert.IsType<SetEmployeeWorkloadLimitsBatchDto>(service.LastBatch);
        Assert.Equal(sessionId, saved.DefenceSessionId);
        Assert.Equal(new SetEmployeeWorkloadLimitItemDto(groupId, employeeId, 4, 5), Assert.Single(saved.Items));
        Assert.Equal("Ліміти збережено.", controller.TempData["Success"]);
    }

    [Fact]
    public async Task SaveAll_WhenValidationFails_ReappliesMatchingPostedCellsAndSkipsUnknownRows()
    {
        Guid sessionId = Guid.NewGuid();
        Guid targetGroupId = Guid.NewGuid();
        Guid targetEmployeeId = Guid.NewGuid();
        FakeWorkloadLimitService service = new() { Page = Page(sessionId, targetEmployeeId, targetGroupId) };
        EmployeeWorkloadLimitsController controller = CreateController(service, CreateValidator(valid: false));
        EmployeeWorkloadLimitsViewModel posted = PostedModel(sessionId, targetEmployeeId, targetGroupId, 8, 9);
        posted.Rows.Add(new EmployeeWorkloadLimitRowViewModel
        {
            EmployeeId = Guid.NewGuid(),
            Cells = [new EmployeeWorkloadLimitCellViewModel { StudyGroupId = targetGroupId, MaxSupervisorStudents = 77 }],
        });

        ViewResult result = Assert.IsType<ViewResult>(await controller.SaveAll(posted, CancellationToken.None));
        EmployeeWorkloadLimitsViewModel model = Assert.IsType<EmployeeWorkloadLimitsViewModel>(result.Model);
        EmployeeWorkloadLimitCellViewModel cell = Assert.Single(Assert.Single(model.Rows).Cells);

        Assert.Equal("Index", result.ViewName);
        Assert.Equal(8, cell.MaxSupervisorStudents);
        Assert.Equal(9, cell.MaxReviewerStudents);
        Assert.Null(service.LastBatch);
    }

    [Fact]
    public async Task SaveAll_WhenServiceRejects_RedisplaysPostedValuesAndError()
    {
        Guid sessionId = Guid.NewGuid();
        Guid groupId = Guid.NewGuid();
        Guid employeeId = Guid.NewGuid();
        FakeWorkloadLimitService service = new()
        {
            Page = Page(sessionId, employeeId, groupId),
            SaveError = new DomainException("Ліміт конфліктує з призначеннями."),
        };
        EmployeeWorkloadLimitsController controller = CreateController(service);

        ViewResult result = Assert.IsType<ViewResult>(
            await controller.SaveAll(PostedModel(sessionId, employeeId, groupId, 6, 7), CancellationToken.None));
        EmployeeWorkloadLimitsViewModel model = Assert.IsType<EmployeeWorkloadLimitsViewModel>(result.Model);
        EmployeeWorkloadLimitCellViewModel cell = Assert.Single(Assert.Single(model.Rows).Cells);

        Assert.Equal("Index", result.ViewName);
        Assert.Equal(6, cell.MaxSupervisorStudents);
        Assert.Equal(7, cell.MaxReviewerStudents);
        Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "Ліміт конфліктує з призначеннями.");
    }

    private static EmployeeWorkloadLimitsController CreateController(
        FakeWorkloadLimitService service,
        IValidator<SetEmployeeWorkloadLimitsBatchDto>? validator = null)
    {
        DefaultHttpContext httpContext = new();
        return new EmployeeWorkloadLimitsController(
            service,
            new FakeDefenceSessionService(),
            validator ?? CreateValidator(valid: true))
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new InMemoryTempDataProvider()),
        };
    }

    private static InlineValidator<SetEmployeeWorkloadLimitsBatchDto> CreateValidator(bool valid)
    {
        InlineValidator<SetEmployeeWorkloadLimitsBatchDto> validator = new();
        if (!valid)
        {
            validator.RuleFor(dto => dto.Items).Must(_ => false).WithMessage("Batch is invalid.");
        }

        return validator;
    }

    private static EmployeeWorkloadLimitsPageDto Page(Guid sessionId, Guid employeeId, Guid groupId) => new(
        sessionId,
        "Сесія",
        [new EmployeeWorkloadLimitGroupDto(groupId, "Група")],
        [new EmployeeWorkloadLimitRowDto(
            employeeId,
            "Працівник",
            "employee@example.invalid",
            [new EmployeeWorkloadLimitCellDto(groupId, 1, 2, 0, 0)])]);

    private static EmployeeWorkloadLimitsViewModel PostedModel(
        Guid sessionId,
        Guid employeeId,
        Guid groupId,
        int maxSupervisorStudents,
        int maxReviewerStudents) => new()
        {
            DefenceSessionId = sessionId,
            Rows =
            [
                new EmployeeWorkloadLimitRowViewModel
                {
                    EmployeeId = employeeId,
                    Cells =
                    [
                        new EmployeeWorkloadLimitCellViewModel
                        {
                            StudyGroupId = groupId,
                            MaxSupervisorStudents = maxSupervisorStudents,
                            MaxReviewerStudents = maxReviewerStudents,
                        },
                    ],
                },
            ],
        };

    private sealed class FakeWorkloadLimitService : IEmployeeWorkloadLimitAdminService
    {
        public EmployeeWorkloadLimitsPageDto? Page { get; init; }
        public DomainException? SaveError { get; init; }
        public SetEmployeeWorkloadLimitsBatchDto? LastBatch { get; private set; }

        public Task<EmployeeWorkloadLimitsPageDto?> GetPageAsync(Guid defenceSessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Page);

        public Task SetLimitAsync(SetEmployeeWorkloadLimitDto request, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SetLimitsBatchAsync(SetEmployeeWorkloadLimitsBatchDto request, CancellationToken cancellationToken = default)
        {
            LastBatch = request;
            return SaveError is null ? Task.CompletedTask : Task.FromException(SaveError);
        }
    }

    private sealed class FakeDefenceSessionService : IDefenceSessionService
    {
        public Task<IReadOnlyList<DefenceSessionListItemDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DefenceSessionListItemDto>>([]);
        public Task<DefenceSessionFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DefenceSessionFormDto?>(null);
        public Task<DefenceSessionDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DefenceSessionDetailsDto?>(null);
        public Task<Guid> CreateAsync(DefenceSessionFormDto form, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.NewGuid());
        public Task UpdateAsync(Guid id, DefenceSessionFormDto form, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ArchiveAsync(Guid id, Guid performedById, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
