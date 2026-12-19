using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DepartmentProgressReportGroupingTests
{
    [Fact]
    public async Task GetReportAsync_MissingUsers_GroupsUnassignedAfterNamedSupervisor()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid department = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        DefenceSession session = new() { Id = Guid.NewGuid(), DepartmentId = department, Year = 2026 };
        db.DefenceSessions.Add(session);
        db.Diplomas.AddRange(
            new Diploma { Id = Guid.NewGuid(), StudentId = student, SupervisorId = supervisor, DefenceSession = session },
            new Diploma { Id = Guid.NewGuid(), StudentId = Guid.NewGuid(), DefenceSession = session });
        await db.SaveChangesAsync();
        IDepartmentContext context = new DepartmentContext(department);
        IDepartmentAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>(
            (_, _) => Task.CompletedTask);
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, _) =>
            method.Name switch
            {
                nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(new Dictionary<Guid, ApplicationUser>
                {
                    [supervisor] = new() { Id = supervisor, FullName = "Alpha Supervisor" },
                    [student] = new() { Id = student, FullName = "Beta Student" },
                }),
                nameof(IUserDisplayQueries.LoadStudyGroupNamesAsync) => Task.FromResult(new Dictionary<Guid, string>()),
                _ => throw new InvalidOperationException(method.Name),
            });
        DepartmentProgressReportService service = new(db, new CurrentDepartmentResolver(context, authorization, db), users);
        var report = await service.GetReportAsync(Guid.NewGuid(), session.Id);
        Assert.NotNull(report);
        Assert.Equal(new[] { "Alpha Supervisor", "Без керівника" }, report.Groups.Select(group => group.SupervisorName));
        Assert.Equal("—", report.Groups[1].Students.Single().StudentFullName);
    }

    private sealed class DepartmentContext(Guid id) : IDepartmentContext
    {
        public Guid? CurrentDepartmentId => id;
        public bool IsSuperAdminImpersonating => false;
    }
}
