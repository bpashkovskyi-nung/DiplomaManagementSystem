using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Infrastructure.Persistence.Queries;

internal sealed class EmployeeWorkloadLimitQueries(ApplicationDbContext dbContext) : IEmployeeWorkloadLimitQueries
{
    public Task<Guid?> GetStudyGroupIdForDiplomaAsync(
        Guid diplomaId,
        CancellationToken cancellationToken = default)
    {
        return (
            from diploma in dbContext.Diplomas.AsNoTracking()
            join student in dbContext.Users.AsNoTracking() on diploma.StudentId equals student.Id
            where diploma.Id == diplomaId
            select student.StudyGroupId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<int?> GetSupervisorLimitAsync(
        Guid studyGroupId,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.EmployeeGroupWorkloadLimits
            .AsNoTracking()
            .Where(limit => limit.StudyGroupId == studyGroupId && limit.EmployeeId == employeeId)
            .Select(limit => limit.MaxSupervisorStudents)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<int?> GetReviewerLimitAsync(
        Guid studyGroupId,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.EmployeeGroupWorkloadLimits
            .AsNoTracking()
            .Where(limit => limit.StudyGroupId == studyGroupId && limit.EmployeeId == employeeId)
            .Select(limit => limit.MaxReviewerStudents)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<int> CountConfirmedSupervisorStudentsAsync(
        Guid studyGroupId,
        Guid employeeId,
        Guid? excludeDiplomaId = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Domain.Entities.Diploma> query =
            from diploma in dbContext.Diplomas.AsNoTracking()
            join student in dbContext.Users.AsNoTracking() on diploma.StudentId equals student.Id
            where student.StudyGroupId == studyGroupId
                  && diploma.SupervisorId == employeeId
                  && diploma.SupervisorAssignmentStatus == SupervisorAssignmentStatus.Confirmed
            select diploma;

        if (excludeDiplomaId.HasValue)
        {
            query = query.Where(diploma => diploma.Id != excludeDiplomaId.Value);
        }

        return query.CountAsync(cancellationToken);
    }

    public Task<int> CountReviewerAssignmentsAsync(
        Guid studyGroupId,
        Guid employeeId,
        Guid? excludeDiplomaId = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Domain.Entities.Diploma> query =
            from diploma in dbContext.Diplomas.AsNoTracking()
            join student in dbContext.Users.AsNoTracking() on diploma.StudentId equals student.Id
            where student.StudyGroupId == studyGroupId
                  && diploma.ReviewerId == employeeId
            select diploma;

        if (excludeDiplomaId.HasValue)
        {
            query = query.Where(diploma => diploma.Id != excludeDiplomaId.Value);
        }

        return query.CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, ReviewerGroupLoad>> GetReviewerLoadsForGroupAsync(
        Guid studyGroupId,
        CancellationToken cancellationToken = default)
    {
        var limits = await dbContext.EmployeeGroupWorkloadLimits
            .AsNoTracking()
            .Where(limit => limit.StudyGroupId == studyGroupId)
            .Select(limit => new { limit.EmployeeId, limit.MaxReviewerStudents })
            .ToListAsync(cancellationToken);

        var counts = await (
                from diploma in dbContext.Diplomas.AsNoTracking()
                join student in dbContext.Users.AsNoTracking() on diploma.StudentId equals student.Id
                where student.StudyGroupId == studyGroupId && diploma.ReviewerId != null
                group diploma by diploma.ReviewerId!.Value
                into assignments
                select new { EmployeeId = assignments.Key, Count = assignments.Count() })
            .ToListAsync(cancellationToken);

        Dictionary<Guid, int> countByEmployee = counts.ToDictionary(item => item.EmployeeId, item => item.Count);
        Dictionary<Guid, ReviewerGroupLoad> loads = [];

        foreach (var limit in limits)
        {
            countByEmployee.TryGetValue(limit.EmployeeId, out int assignedCount);
            loads[limit.EmployeeId] = new ReviewerGroupLoad(assignedCount, limit.MaxReviewerStudents);
        }

        foreach ((Guid employeeId, int assignedCount) in countByEmployee)
        {
            if (!loads.ContainsKey(employeeId))
            {
                loads[employeeId] = new ReviewerGroupLoad(assignedCount, null);
            }
        }

        return loads;
    }
}
