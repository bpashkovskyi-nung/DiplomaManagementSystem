using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DepartmentReportScopeTests
{
    [Fact]
    public async Task GetReportAsync_OtherDepartmentSession_ReturnsNull()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid departmentId = Guid.NewGuid();
        Guid otherSessionId = Guid.NewGuid();
        db.DefenceSessions.Add(new DefenceSession
        {
            Id = otherSessionId,
            DepartmentId = Guid.NewGuid(),
        });
        await db.SaveChangesAsync();

        IDepartmentContext context = new ScopedDepartment(departmentId);
        IDepartmentAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>(
            (_, _) => Task.CompletedTask);
        CurrentDepartmentResolver resolver = new(context, authorization, db);
        DepartmentProgressReportService service = new(db, resolver, null!);

        Assert.Null(await service.GetReportAsync(Guid.NewGuid(), otherSessionId));
    }

    private sealed class ScopedDepartment(Guid id) : IDepartmentContext
    {
        public Guid? CurrentDepartmentId => id;
        public bool IsSuperAdminImpersonating => false;
    }
}
