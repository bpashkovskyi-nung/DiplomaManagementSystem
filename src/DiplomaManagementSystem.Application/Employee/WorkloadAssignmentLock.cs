using DiplomaManagementSystem.Application.Persistence.Contracts;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Employee;

internal static class WorkloadAssignmentLock
{
    public static async Task AcquireAsync(
        IApplicationDbContext context,
        Guid diplomaId,
        CancellationToken cancellationToken)
    {
        if (context is not DbContext dbContext || !dbContext.Database.IsRelational())
        {
            return;
        }

        Guid? groupId = await (
            from diploma in context.Diplomas.AsNoTracking()
            join student in context.Users.AsNoTracking() on diploma.StudentId equals student.Id
            where diploma.Id == diplomaId
            select student.StudyGroupId).FirstOrDefaultAsync(cancellationToken);

        if (groupId.HasValue)
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE study_groups SET "Id" = "Id" WHERE "Id" = {groupId.Value}""",
                cancellationToken);
        }
    }
}
