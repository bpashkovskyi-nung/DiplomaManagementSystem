using DiplomaManagementSystem.Application.Persistence.Contracts;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Documents;

internal static class DiplomaDocumentLock
{
    public static async Task AcquireAsync(
        IApplicationDbContext context,
        Guid diplomaId,
        CancellationToken cancellationToken)
    {
        DbContext dbContext = (DbContext)context;
        if (!dbContext.Database.IsRelational())
        {
            return;
        }

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE diplomas SET "Id" = "Id" WHERE "Id" = {diplomaId}""",
            cancellationToken);
    }
}
