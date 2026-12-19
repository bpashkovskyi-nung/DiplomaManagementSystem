using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class AnnualRoleQueryScopeTests
{
    [Fact]
    public async Task RoleAccess_RequiresMatchingEmployeeSessionAndRole()
    {
        Guid employee = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.AnnualRoleAssignments.AddRange(
            new AnnualRoleAssignment { Id = Guid.NewGuid(), EmployeeId = employee, DefenceSessionId = session, RoleType = AnnualRoleType.ExamCommissionSecretary },
            new AnnualRoleAssignment { Id = Guid.NewGuid(), EmployeeId = employee, DefenceSessionId = Guid.NewGuid(), RoleType = AnnualRoleType.FormattingReviewer });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        IAnnualRoleQueries queries = new AnnualRoleQueries(db);

        Assert.True(await queries.IsSecretaryAsync(employee));
        Assert.True(await queries.CanAccessSessionAsSecretaryAsync(employee, session));
        Assert.False(await queries.CanAccessSessionAsSecretaryAsync(employee, Guid.NewGuid()));
        Assert.False(await queries.HasRoleForSessionAsync(employee, session, AnnualRoleType.FormattingReviewer));
        Assert.Equal(session, Assert.Single(await queries.GetSessionIdsAsync(employee, AnnualRoleType.ExamCommissionSecretary)));
        Assert.Equal(employee, await queries.GetEmployeeIdForSessionRoleAsync(session, AnnualRoleType.ExamCommissionSecretary));
        Assert.Null(await queries.GetEmployeeIdForSessionRoleAsync(session, AnnualRoleType.AntiPlagiarismOfficer));
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
