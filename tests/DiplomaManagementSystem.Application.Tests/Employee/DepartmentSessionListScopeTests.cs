using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DepartmentSessionListScopeTests
{
    [Fact]
    public async Task ListDepartmentSessionsAsync_ReturnsOnlyScopedSessionsInDescendingOrder()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid department = Guid.NewGuid();
        Guid employee = Guid.NewGuid();
        Guid newest = Guid.NewGuid();
        Guid sameYear = Guid.NewGuid();
        Guid older = Guid.NewGuid();
        DateTimeOffset created = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        db.DefenceSessions.AddRange(
            Session(older, department, 2025, created),
            Session(sameYear, department, 2026, created),
            Session(newest, department, 2026, created.AddDays(1)),
            Session(Guid.NewGuid(), Guid.NewGuid(), 2027, created.AddDays(2)));
        await db.SaveChangesAsync();

        IDepartmentContext context = WorkflowBoundaryTests.Stub.Make<IDepartmentContext>((_, _) => (Guid?)department);
        IDepartmentAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDepartmentAuthorizationService.EnsureDepartmentEmployeeAccessAsync), method.Name);
            Assert.Equal(employee, args[0]);
            Assert.Equal(department, args[1]);
            return Task.CompletedTask;
        });
        DepartmentProgressReportService service = new(db, new CurrentDepartmentResolver(context, authorization, db), null!);

        var sessions = await service.ListDepartmentSessionsAsync(employee);

        Assert.Equal(new[] { newest, sameYear, older }, sessions.Select(session => session.SessionId));
        Assert.All(sessions, session => Assert.False(string.IsNullOrWhiteSpace(session.Label)));
        Assert.Contains("2026", sessions[0].Label, StringComparison.Ordinal);
        Assert.Contains("2025", sessions[2].Label, StringComparison.Ordinal);
    }

    private static DefenceSession Session(Guid id, Guid department, int year, DateTimeOffset created) => new()
    {
        Id = id,
        DepartmentId = department,
        Year = year,
        Type = DefenceSessionType.Bachelor,
        Semester = 1,
        CreatedAt = created,
    };
}
