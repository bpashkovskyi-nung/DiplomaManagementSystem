using System.Globalization;

using DiplomaManagementSystem.Application.Admin.ActivityLog.Contracts;
using DiplomaManagementSystem.Application.Admin.ActivityLog.Dtos;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class ActivityLogControllerTests
{
    [Fact]
    public async Task Index_WithoutDepartment_ForbidsAndDoesNotQuery()
    {
        FakeActivityLogService service = new();
        ActivityLogController controller = CreateController(service, null);

        IActionResult result = await controller.Index(null, null, null, null, null, null, null);

        Assert.IsType<ForbidResult>(result);
        Assert.Null(service.LastFilter);
    }

    [Fact]
    public async Task Index_WithFilters_ParsesDatesAndBuildsActivityViewModel()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        try
        {
            Guid departmentId = Guid.NewGuid();
            Guid sessionId = Guid.NewGuid();
            Guid actorId = Guid.NewGuid();
            Guid entityId = Guid.Parse("61b83c87-8cf0-4a5f-9841-00f25c22f730");
            FakeActivityLogService service = new()
            {
                Page = new ActivityLogPageDto(
                    [new ActivityLogItemDto(
                        Guid.NewGuid(), DateTimeOffset.UnixEpoch, actorId, "Користувач", "user@example.invalid",
                        nameof(Diploma), entityId, "Create", null, "new", sessionId, "2026 — Бакалавр", "Live", "Exact")],
                    2,
                    50,
                    51,
                    [new ActivityLogOptionDto(sessionId, "Сесія 2026")],
                    [new ActivityLogOptionDto(actorId, "Користувач")],
                    ["Create"],
                    [nameof(Diploma)],
                    70),
            };
            ActivityLogController controller = CreateController(service, departmentId);

            ViewResult result = Assert.IsType<ViewResult>(await controller.Index(
                "2026-12-01",
                "December 14, 2026",
                sessionId,
                actorId,
                "Create",
                nameof(Diploma),
                " query ",
                page: 2));
            ActivityLogViewModel model = Assert.IsType<ActivityLogViewModel>(result.Model);

            Assert.Equal(new DateOnly(2026, 12, 1), model.FromDate);
            Assert.Equal(new DateOnly(2026, 12, 14), model.ToDate);
            Assert.Equal(sessionId, model.SessionId);
            Assert.Equal(actorId, model.ActorId);
            Assert.Equal(" query ", model.Search);
            Assert.Equal(2, model.Page);
            Assert.Equal(2, model.TotalPages);
            Assert.Equal(70, model.TotalAuditRows);
            Assert.Equal(2, model.Sessions.Count);
            Assert.Equal("Усі сесії", model.Sessions[0].Text);
            Assert.True(model.Sessions[1].Selected);
            Assert.Equal(2, model.Actors.Count);
            Assert.True(model.Actors[1].Selected);
            Assert.Equal("Створено: диплом", model.Items[0].WhatHappened);
            Assert.StartsWith("Диплом · ", model.Items[0].EntityDisplay, StringComparison.Ordinal);
            Assert.Equal("2026 — Бакалавр", model.Items[0].SessionDisplay);
            Assert.Equal(departmentId, service.LastDepartmentId);
            Assert.True(service.LastIncludeUnscoped);
            Assert.Equal(new DateOnly(2026, 12, 1), service.LastFilter!.FromDate);
            Assert.Equal(new DateOnly(2026, 12, 14), service.LastFilter.ToDate);
            Assert.Equal("Create", service.LastFilter.Action);
            Assert.Equal(" query ", service.LastFilter.Search);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task Index_InvalidDatesAndZeroPageSizeUseEmptyDatesAndMinimumOnePage()
    {
        FakeActivityLogService service = new()
        {
            Page = new ActivityLogPageDto([], 1, 0, 0, [], [], [], [], 0),
        };
        ActivityLogController controller = CreateController(service, Guid.NewGuid());

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index(
            " ", "not a date", null, null, null, null, null));

        ActivityLogViewModel model = Assert.IsType<ActivityLogViewModel>(result.Model);
        Assert.Null(model.FromDate);
        Assert.Null(model.ToDate);
        Assert.Equal(1, model.TotalPages);
        Assert.Equal(1, model.Sessions.Count);
        Assert.Equal(1, model.Actors.Count);
        Assert.Equal(1, model.Actions.Count);
        Assert.Equal(1, model.EntityTypes.Count);
        Assert.Null(service.LastFilter!.FromDate);
        Assert.Null(service.LastFilter.ToDate);
    }

    private static ActivityLogController CreateController(FakeActivityLogService service, Guid? departmentId) =>
        new(service, new FakeDepartmentContext(departmentId), new FakeDefenceSessionService())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    private sealed class FakeActivityLogService : IActivityLogService
    {
        public ActivityLogPageDto Page { get; init; } = new([], 1, 50, 0, [], [], [], [], 0);
        public Guid? LastDepartmentId { get; private set; }
        public bool LastIncludeUnscoped { get; private set; }
        public ActivityLogFilterDto? LastFilter { get; private set; }

        public Task<ActivityLogPageDto> GetPageAsync(
            Guid departmentId,
            bool includeUnscoped,
            ActivityLogFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            LastDepartmentId = departmentId;
            LastIncludeUnscoped = includeUnscoped;
            LastFilter = filter;
            return Task.FromResult(Page);
        }
    }

    private sealed class FakeDepartmentContext(Guid? departmentId) : IDepartmentContext
    {
        public Guid? CurrentDepartmentId => departmentId;
        public bool IsSuperAdminImpersonating => false;
    }

    private sealed class FakeDefenceSessionService : IDefenceSessionService
    {
        public Task<IReadOnlyList<DefenceSessionListItemDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DefenceSessionListItemDto>>([]);
        public Task<DefenceSessionDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DefenceSessionDetailsDto?>(null);
        public Task<DefenceSessionFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DefenceSessionFormDto?>(null);
        public Task<Guid> CreateAsync(DefenceSessionFormDto form, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.NewGuid());
        public Task UpdateAsync(Guid id, DefenceSessionFormDto form, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ArchiveAsync(Guid id, Guid performedById, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
