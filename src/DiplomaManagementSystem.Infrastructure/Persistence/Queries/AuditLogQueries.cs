using DiplomaManagementSystem.Application.Admin.ActivityLog.Dtos;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Infrastructure.Persistence.Queries;

internal sealed class AuditLogQueries(ApplicationDbContext dbContext) : IAuditLogQueries
{
    private const int PageSize = 50;

    public async Task<ActivityLogPageDto> GetPageAsync(
        Guid departmentId,
        bool includeUnscoped,
        ActivityLogFilterDto filter,
        CancellationToken cancellationToken = default)
    {
        int totalAuditRows = await dbContext.AuditLogs.CountAsync(cancellationToken);
        // Activity Log is a global Admin view. Session/department values remain
        // visible as data, but they must not hide the audit history itself.
        IQueryable<AuditLog> scopedQuery = dbContext.AuditLogs.AsNoTracking();

        bool hasFilters =
            filter.FromDate is { } fromFilter && fromFilter != default
            || filter.ToDate is { } toFilter && toFilter != default
            || filter.SessionId is { } sessionFilter && sessionFilter != Guid.Empty
            || filter.ActorId is { } actorFilter && actorFilter != Guid.Empty
            || !string.IsNullOrWhiteSpace(filter.Action)
            || !string.IsNullOrWhiteSpace(filter.EntityType)
            || !string.IsNullOrWhiteSpace(filter.Search);

        if (!hasFilters)
        {
            filter = filter with
            {
                FromDate = null,
                ToDate = null,
                SessionId = null,
                ActorId = null,
                Action = null,
                EntityType = null,
                Search = null,
            };
        }

        if (filter.FromDate is DateOnly fromDate)
        {
            DateTimeOffset from = new(
                fromDate.ToDateTime(TimeOnly.MinValue),
                TimeSpan.Zero);
            scopedQuery = scopedQuery.Where(log => log.PerformedAt >= from);
        }

        if (filter.ToDate is DateOnly toDate)
        {
            DateTimeOffset toExclusive = new(
                toDate.AddDays(1).ToDateTime(TimeOnly.MinValue),
                TimeSpan.Zero);
            scopedQuery = scopedQuery.Where(log => log.PerformedAt < toExclusive);
        }

        if (filter.SessionId is Guid sessionId && sessionId != Guid.Empty)
        {
            scopedQuery = scopedQuery.Where(log => log.DefenceSessionId == sessionId);
        }

        if (filter.ActorId is Guid actorId && actorId != Guid.Empty)
        {
            scopedQuery = scopedQuery.Where(log => log.PerformedById == actorId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            scopedQuery = scopedQuery.Where(log => log.Action == filter.Action);
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityType))
        {
            scopedQuery = scopedQuery.Where(log => log.EntityType == filter.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            string search = filter.Search.Trim();
            scopedQuery = scopedQuery.Where(log =>
                log.Action.Contains(search)
                || log.EntityType.Contains(search)
                || log.EntityId.ToString().Contains(search)
                || (log.OldValue != null && log.OldValue.Contains(search))
                || (log.NewValue != null && log.NewValue.Contains(search))
                || dbContext.Users.Any(user =>
                    user.Id == log.PerformedById
                    && (user.FullName.Contains(search)
                        || (user.Email != null && user.Email.Contains(search)))));
        }

        int totalCount = await scopedQuery.CountAsync(cancellationToken);
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
        int page = Math.Clamp(filter.Page, 1, totalPages);

        List<ActivityLogRow> rows = await (
                from log in scopedQuery
                join actor in dbContext.Users.AsNoTracking()
                    on log.PerformedById equals actor.Id into actorJoin
                from actor in actorJoin.DefaultIfEmpty()
                join session in dbContext.DefenceSessions.AsNoTracking()
                    on log.DefenceSessionId equals session.Id into sessionJoin
                from session in sessionJoin.DefaultIfEmpty()
                orderby log.PerformedAt descending, log.Id descending
                select new ActivityLogRow(
                    log.Id,
                    log.PerformedAt,
                    log.PerformedById,
                    actor == null
                        ? log.ActorNameSnapshot ?? "Невідомо"
                        : actor.FullName,
                    actor == null ? null : actor.Email,
                    log.EntityType,
                    log.EntityId,
                    log.Action,
                    log.OldValue,
                    log.NewValue,
                    log.DefenceSessionId,
                    session == null ? null : session.Year,
                    session == null ? null : session.Type,
                    session == null ? null : session.Semester,
                    log.Provenance,
                    log.Confidence))
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync(cancellationToken);

        List<SessionOptionRow> sessionRows = await dbContext.DefenceSessions
            .AsNoTracking()
            .Where(session => session.DepartmentId == departmentId)
            .OrderByDescending(session => session.Year)
            .ThenByDescending(session => session.CreatedAt)
            .Select(session => new SessionOptionRow(
                session.Id,
                session.Year,
                session.Type,
                session.Semester))
            .ToListAsync(cancellationToken);
        List<ActivityLogOptionDto> sessions = sessionRows
            .Select(session => new ActivityLogOptionDto(
                session.Id,
                SecretarySessionLabel.Format(session.Year, session.Type, session.Semester)))
            .ToList();

        var actorRows = await (
                from log in scopedQuery
                join actor in dbContext.Users.AsNoTracking()
                    on log.PerformedById equals actor.Id
                select new
                {
                    actor.Id,
                    actor.FullName,
                })
            .Distinct()
            .OrderBy(option => option.FullName)
            .ToListAsync(cancellationToken);
        List<ActivityLogOptionDto> actors = actorRows
            .Select(actor => new ActivityLogOptionDto(actor.Id, actor.FullName))
            .ToList();

        List<string> actions = await scopedQuery
            .Select(log => log.Action)
            .Distinct()
            .OrderBy(action => action)
            .ToListAsync(cancellationToken);

        List<string> entityTypes = await scopedQuery
            .Select(log => log.EntityType)
            .Distinct()
            .OrderBy(entityType => entityType)
            .ToListAsync(cancellationToken);

        return new ActivityLogPageDto(
            rows
                .Select(row => new ActivityLogItemDto(
                    row.Id,
                    row.PerformedAt,
                    row.PerformedById,
                    row.ActorName,
                    row.ActorEmail,
                    row.EntityType,
                    row.EntityId,
                    row.Action,
                    row.OldValue,
                    row.NewValue,
                    row.DefenceSessionId,
                    row.SessionYear.HasValue
                        ? SecretarySessionLabel.Format(
                            row.SessionYear.Value,
                            row.SessionType!.Value,
                            row.SessionSemester)
                        : null,
                    row.Provenance,
                    row.Confidence))
                .ToList(),
            page,
            PageSize,
            totalCount,
            sessions,
            actors,
            actions,
            entityTypes,
            totalAuditRows);
    }

    private sealed record ActivityLogRow(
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
        int? SessionYear,
        Domain.Enums.DefenceSessionType? SessionType,
        int? SessionSemester,
        string Provenance,
        string Confidence);

    private sealed record SessionOptionRow(
        Guid Id,
        int Year,
        Domain.Enums.DefenceSessionType Type,
        int? Semester);

}
