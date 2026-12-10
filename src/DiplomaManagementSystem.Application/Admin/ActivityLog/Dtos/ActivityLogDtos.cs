namespace DiplomaManagementSystem.Application.Admin.ActivityLog.Dtos;

public sealed record ActivityLogFilterDto(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? SessionId = null,
    Guid? ActorId = null,
    string? Action = null,
    string? EntityType = null,
    string? Search = null,
    int Page = 1);

public sealed record ActivityLogItemDto(
    Guid Id,
    DateTimeOffset PerformedAt,
    Guid? PerformedById,
    string ActorName,
    string? ActorEmail,
    string EntityType,
    Guid EntityId,
    string Action,
    string? OldValue,
    string? NewValue,
    Guid? DefenceSessionId,
    string? SessionLabel,
    string Provenance,
    string Confidence);

public sealed record ActivityLogOptionDto(Guid Id, string Label);

public sealed record ActivityLogPageDto(
    IReadOnlyList<ActivityLogItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<ActivityLogOptionDto> Sessions,
    IReadOnlyList<ActivityLogOptionDto> Actors,
    IReadOnlyList<string> Actions,
    IReadOnlyList<string> EntityTypes,
    int TotalAuditRows);
