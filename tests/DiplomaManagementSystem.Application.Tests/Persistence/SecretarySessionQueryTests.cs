using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class SecretarySessionQueryTests
{
    [Fact]
    public async Task AccessibleSessions_OnlySecretaryAssignmentsOrderedByYear()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid employee = Guid.NewGuid();
        DefenceSession old = new() { Id = Guid.NewGuid(), Year = 2024 };
        DefenceSession recent = new() { Id = Guid.NewGuid(), Year = 2026 };
        DefenceSession other = new() { Id = Guid.NewGuid(), Year = 2025 };
        db.DefenceSessions.AddRange(old, recent, other);
        db.AnnualRoleAssignments.AddRange(
            new AnnualRoleAssignment { Id = Guid.NewGuid(), EmployeeId = employee, DefenceSessionId = old.Id, RoleType = AnnualRoleType.ExamCommissionSecretary },
            new AnnualRoleAssignment { Id = Guid.NewGuid(), EmployeeId = employee, DefenceSessionId = recent.Id, RoleType = AnnualRoleType.ExamCommissionSecretary },
            new AnnualRoleAssignment { Id = Guid.NewGuid(), EmployeeId = employee, DefenceSessionId = other.Id, RoleType = AnnualRoleType.FormattingReviewer });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var sessions = await new AnnualRoleQueries(db).ListAccessibleSecretarySessionsAsync(employee);

        Assert.Equal(new[] { 2026, 2024 }, sessions.Select(s => s.Year));
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
