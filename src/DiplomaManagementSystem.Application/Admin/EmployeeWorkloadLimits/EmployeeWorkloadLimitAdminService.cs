using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Contracts;
using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Dtos;
using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits;

internal sealed class EmployeeWorkloadLimitAdminService(
    IApplicationDbContext dbContext,
    IUserDisplayQueries userDisplayQueries,
    CurrentDepartmentResolver currentDepartmentResolver,
    IDepartmentAuthorizationService departmentAuthorization) : IEmployeeWorkloadLimitAdminService
{
    public async Task<EmployeeWorkloadLimitsPageDto?> GetPageAsync(
        Guid defenceSessionId,
        CancellationToken cancellationToken = default)
    {
        DefenceSession? session = await GetScopedSessionAsync(defenceSessionId, cancellationToken);
        if (session is null)
        {
            return null;
        }

        List<StudyGroup> groups = await dbContext.StudyGroups
            .AsNoTracking()
            .Where(group => group.DefenceSessionId == defenceSessionId)
            .OrderBy(group => group.Name)
            .ToListAsync(cancellationToken);

        List<UserOption> employees = await userDisplayQueries.LoadEmployeeOptionsForDepartmentAsync(
            session.DepartmentId,
            cancellationToken);

        List<Guid> groupIds = groups.Select(group => group.Id).ToList();

        Dictionary<(Guid StudyGroupId, Guid EmployeeId), EmployeeGroupWorkloadLimit> limits =
            await dbContext.EmployeeGroupWorkloadLimits
                .AsNoTracking()
                .Where(limit => groupIds.Contains(limit.StudyGroupId))
                .ToDictionaryAsync(
                    limit => (limit.StudyGroupId, limit.EmployeeId),
                    cancellationToken);

        var supervisorCounts = await (
                from diploma in dbContext.Diplomas.AsNoTracking()
                join student in dbContext.Users.AsNoTracking() on diploma.StudentId equals student.Id
                where diploma.DefenceSessionId == defenceSessionId
                      && diploma.SupervisorId.HasValue
                      && diploma.SupervisorAssignmentStatus == SupervisorAssignmentStatus.Confirmed
                      && student.StudyGroupId.HasValue
                group diploma by new { StudyGroupId = student.StudyGroupId!.Value, EmployeeId = diploma.SupervisorId!.Value }
                into grouped
                select new
                {
                    grouped.Key.StudyGroupId,
                    grouped.Key.EmployeeId,
                    Count = grouped.Count(),
                })
            .ToListAsync(cancellationToken);

        Dictionary<(Guid StudyGroupId, Guid EmployeeId), int> supervisorCountByKey =
            supervisorCounts.ToDictionary(
                item => (item.StudyGroupId, item.EmployeeId),
                item => item.Count);

        var reviewerCounts = await (
                from diploma in dbContext.Diplomas.AsNoTracking()
                join student in dbContext.Users.AsNoTracking() on diploma.StudentId equals student.Id
                where diploma.DefenceSessionId == defenceSessionId
                      && diploma.ReviewerId.HasValue
                      && student.StudyGroupId.HasValue
                group diploma by new { StudyGroupId = student.StudyGroupId!.Value, EmployeeId = diploma.ReviewerId!.Value }
                into grouped
                select new
                {
                    grouped.Key.StudyGroupId,
                    grouped.Key.EmployeeId,
                    Count = grouped.Count(),
                })
            .ToListAsync(cancellationToken);

        Dictionary<(Guid StudyGroupId, Guid EmployeeId), int> reviewerCountByKey =
            reviewerCounts.ToDictionary(
                item => (item.StudyGroupId, item.EmployeeId),
                item => item.Count);

        List<EmployeeWorkloadLimitRowDto> rows = [];
        foreach (UserOption employee in employees)
        {
            List<EmployeeWorkloadLimitCellDto> cells = [];
            foreach (StudyGroup group in groups)
            {
                (Guid StudyGroupId, Guid EmployeeId) key = (group.Id, employee.Id);
                limits.TryGetValue(key, out EmployeeGroupWorkloadLimit? limit);
                supervisorCountByKey.TryGetValue(key, out int supervisorCount);
                reviewerCountByKey.TryGetValue(key, out int reviewerCount);

                cells.Add(new EmployeeWorkloadLimitCellDto(
                    group.Id,
                    limit?.MaxSupervisorStudents,
                    limit?.MaxReviewerStudents,
                    supervisorCount,
                    reviewerCount));
            }

            rows.Add(new EmployeeWorkloadLimitRowDto(
                employee.Id,
                employee.FullName,
                employee.Email,
                cells));
        }

        string sessionLabel = SecretarySessionLabel.Format(session.Year, session.Type, session.Semester);

        return new EmployeeWorkloadLimitsPageDto(
            defenceSessionId,
            sessionLabel,
            groups.Select(group => new EmployeeWorkloadLimitGroupDto(group.Id, group.Name)).ToList(),
            rows);
    }

    public async Task SetLimitAsync(SetEmployeeWorkloadLimitDto request, CancellationToken cancellationToken = default)
    {
        DefenceSession session = await GetScopedSessionAsync(request.DefenceSessionId, cancellationToken)
                                 ?? throw new DomainException($"Defence session {request.DefenceSessionId} not found.");

        await EnsureGroupInSessionAsync(request.StudyGroupId, request.DefenceSessionId, cancellationToken);

        await UpsertLimitAsync(
            session,
            request.StudyGroupId,
            request.EmployeeId,
            request.MaxSupervisorStudents,
            request.MaxReviewerStudents,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SetLimitsBatchAsync(
        SetEmployeeWorkloadLimitsBatchDto request,
        CancellationToken cancellationToken = default)
    {
        DefenceSession session = await GetScopedSessionAsync(request.DefenceSessionId, cancellationToken)
                                 ?? throw new DomainException($"Defence session {request.DefenceSessionId} not found.");

        HashSet<Guid> sessionGroupIds = await dbContext.StudyGroups
            .AsNoTracking()
            .Where(group => group.DefenceSessionId == request.DefenceSessionId)
            .Select(group => group.Id)
            .ToHashSetAsync(cancellationToken);

        foreach (SetEmployeeWorkloadLimitItemDto item in request.Items)
        {
            if (!sessionGroupIds.Contains(item.StudyGroupId))
            {
                throw new DomainException($"Study group {item.StudyGroupId} not found in session.");
            }

            await UpsertLimitAsync(
                session,
                item.StudyGroupId,
                item.EmployeeId,
                item.MaxSupervisorStudents,
                item.MaxReviewerStudents,
                cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task UpsertLimitAsync(
        DefenceSession session,
        Guid studyGroupId,
        Guid employeeId,
        int? maxSupervisorStudents,
        int? maxReviewerStudents,
        CancellationToken cancellationToken)
    {
        bool employeeExists = await userDisplayQueries.IsActiveDepartmentEmployeeAsync(
            employeeId,
            session.DepartmentId,
            cancellationToken);

        if (!employeeExists)
        {
            throw new DomainException($"Employee {employeeId} not found.");
        }

        if (!maxSupervisorStudents.HasValue && !maxReviewerStudents.HasValue)
        {
            EmployeeGroupWorkloadLimit? existingToRemove = await dbContext.EmployeeGroupWorkloadLimits
                .FirstOrDefaultAsync(
                    limit => limit.StudyGroupId == studyGroupId
                             && limit.EmployeeId == employeeId,
                    cancellationToken);

            if (existingToRemove is not null)
            {
                dbContext.EmployeeGroupWorkloadLimits.Remove(existingToRemove);
            }

            return;
        }

        EmployeeGroupWorkloadLimit? existing = await dbContext.EmployeeGroupWorkloadLimits
            .FirstOrDefaultAsync(
                limit => limit.StudyGroupId == studyGroupId
                         && limit.EmployeeId == employeeId,
                cancellationToken);

        if (existing is not null)
        {
            existing.MaxSupervisorStudents = maxSupervisorStudents;
            existing.MaxReviewerStudents = maxReviewerStudents;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            dbContext.EmployeeGroupWorkloadLimits.Add(new EmployeeGroupWorkloadLimit
            {
                Id = Guid.NewGuid(),
                StudyGroupId = studyGroupId,
                EmployeeId = employeeId,
                MaxSupervisorStudents = maxSupervisorStudents,
                MaxReviewerStudents = maxReviewerStudents,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
        }
    }

    private async Task EnsureGroupInSessionAsync(
        Guid studyGroupId,
        Guid defenceSessionId,
        CancellationToken cancellationToken)
    {
        bool belongs = await dbContext.StudyGroups
            .AsNoTracking()
            .AnyAsync(
                group => group.Id == studyGroupId && group.DefenceSessionId == defenceSessionId,
                cancellationToken);

        if (!belongs)
        {
            throw new DomainException($"Study group {studyGroupId} not found in session.");
        }
    }

    private async Task<DefenceSession?> GetScopedSessionAsync(Guid defenceSessionId, CancellationToken cancellationToken)
    {
        DefenceSession? session = await dbContext.DefenceSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == defenceSessionId, cancellationToken);

        if (session is null)
        {
            return null;
        }

        Guid departmentId = await currentDepartmentResolver.ResolveRequiredScopedDepartmentIdAsync(cancellationToken);
        await departmentAuthorization.EnsureSessionInDepartmentAsync(defenceSessionId, departmentId, cancellationToken);
        return session;
    }
}
