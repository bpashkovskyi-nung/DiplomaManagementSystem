using System.Globalization;

using DiplomaManagementSystem.Application.Admin.ActivityLog.Contracts;
using DiplomaManagementSystem.Application.Admin.ActivityLog.Dtos;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace DiplomaManagementSystem.Web.Areas.Admin.Controllers;

public sealed class ActivityLogController(
    IActivityLogService activityLogService,
    IDepartmentContext departmentContext,
    IDefenceSessionService defenceSessionService) : AdminControllerBase(defenceSessionService)
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? fromDate,
        string? toDate,
        Guid? sessionId,
        Guid? actorId,
        [FromQuery(Name = "action")] string? actionFilter,
        string? entityType,
        string? search,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        if (departmentContext.CurrentDepartmentId is not Guid departmentId)
        {
            return Forbid();
        }

        DateOnly? parsedFromDate = ParseDate(fromDate);
        DateOnly? parsedToDate = ParseDate(toDate);

        ActivityLogFilterDto filter = new(
            parsedFromDate,
            parsedToDate,
            sessionId,
            actorId,
            actionFilter,
            entityType,
            search,
            page);

        ActivityLogPageDto result = await activityLogService.GetPageAsync(
            departmentId,
            includeUnscoped: true,
            filter,
            cancellationToken);

        List<ActivityLogItemViewModel> items = result.Items
            .Select(item => new ActivityLogItemViewModel
            {
                PerformedAt = item.PerformedAt,
                ActorDisplay = item.ActorName,
                WhatHappened = ActivityLogDisplayFormatter.FormatAction(
                    item.Action,
                    item.EntityType),
                EntityDisplay = ActivityLogDisplayFormatter.FormatEntity(
                    item.EntityId,
                    item.EntityType),
                SessionDisplay = item.SessionLabel ?? "Без сесії",
            })
            .ToList();

        ActivityLogViewModel model = new()
        {
            FromDate = parsedFromDate,
            ToDate = parsedToDate,
            SessionId = sessionId,
            ActorId = actorId,
            Action = actionFilter,
            EntityType = entityType,
            Search = search,
            Sessions = result.Sessions
                .Select(option => new SelectListItem(
                    option.Label,
                    option.Id.ToString(),
                    option.Id == sessionId))
                .Prepend(new SelectListItem("Усі сесії", string.Empty))
                .ToList(),
            Actors = result.Actors
                .Select(option => new SelectListItem(
                    option.Label,
                    option.Id.ToString(),
                    option.Id == actorId))
                .Prepend(new SelectListItem("Усі виконавці", string.Empty))
                .ToList(),
            Actions = result.Actions
                .Select(value => new SelectListItem(value, value, value == actionFilter))
                .Prepend(new SelectListItem("Усі дії", string.Empty))
                .ToList(),
            EntityTypes = result.EntityTypes
                .Select(value => new SelectListItem(value, value, value == entityType))
                .Prepend(new SelectListItem("Усі сутності", string.Empty))
                .ToList(),
            Items = items,
            Page = result.Page,
            TotalPages = Math.Max(
                1,
                (int)Math.Ceiling(result.TotalCount / (double)result.PageSize)),
            TotalCount = result.TotalCount,
            TotalAuditRows = result.TotalAuditRows,
        };

        return View(model);
    }

    private static DateOnly? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateOnly.TryParseExact(
                   value,
                   "yyyy-MM-dd",
                   CultureInfo.InvariantCulture,
                   DateTimeStyles.None,
                   out DateOnly parsed))
        {
            return parsed;
        }

        return DateOnly.TryParse(
            value,
            CultureInfo.CurrentCulture,
            DateTimeStyles.None,
            out parsed)
            ? parsed
            : null;
    }
}
