using Microsoft.AspNetCore.Mvc.Rendering;

namespace DiplomaManagementSystem.Web.Areas.Admin.Models;

public sealed class ActivityLogViewModel
{
    public DateOnly? FromDate { get; init; }

    public DateOnly? ToDate { get; init; }

    public Guid? SessionId { get; init; }

    public Guid? ActorId { get; init; }

    public string? Action { get; init; }

    public string? EntityType { get; init; }

    public string? Search { get; init; }

    public IReadOnlyList<SelectListItem> Sessions { get; init; } = [];

    public IReadOnlyList<SelectListItem> Actors { get; init; } = [];

    public IReadOnlyList<SelectListItem> Actions { get; init; } = [];

    public IReadOnlyList<SelectListItem> EntityTypes { get; init; } = [];

    public IReadOnlyList<ActivityLogItemViewModel> Items { get; init; } = [];

    public int Page { get; init; }

    public int TotalPages { get; init; }

    public int TotalCount { get; init; }

    public int TotalAuditRows { get; init; }

    public bool HasPreviousPage => Page > 1;

    public bool HasNextPage => Page < TotalPages;
}

public sealed class ActivityLogItemViewModel
{
    public DateTimeOffset PerformedAt { get; init; }

    public string ActorDisplay { get; init; } = string.Empty;

    public string WhatHappened { get; init; } = string.Empty;

    public string EntityDisplay { get; init; } = string.Empty;

    public string SessionDisplay { get; init; } = "Без сесії";
}
