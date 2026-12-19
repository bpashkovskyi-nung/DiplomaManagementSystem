using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class SupervisorProgressOrderingTests
{
    [Fact]
    public async Task GetPageAsync_DefaultSession_SelectsLatestAndSortsOnlyConfirmedStudents()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid supervisor = Guid.NewGuid();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid latest = Guid.NewGuid();
        DefenceSession session = new() { Id = latest, Year = 2026, Type = DefenceSessionType.Master };
        db.Diplomas.AddRange(
            new Diploma
            {
                Id = Guid.NewGuid(),
                StudentId = first,
                SupervisorId = supervisor,
                SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
                DefenceSession = session
            },
            new Diploma
            {
                Id = Guid.NewGuid(),
                StudentId = second,
                SupervisorId = supervisor,
                SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
                DefenceSession = session
            },
            new Diploma
            {
                Id = Guid.NewGuid(),
                StudentId = Guid.NewGuid(),
                SupervisorId = supervisor,
                SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
                DefenceSession = session
            },
            new Diploma
            {
                Id = Guid.NewGuid(),
                StudentId = Guid.NewGuid(),
                SupervisorId = supervisor,
                SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
                DefenceSession = new DefenceSession { Id = Guid.NewGuid(), Year = 2025 }
            });
        await db.SaveChangesAsync();
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) =>
            method.Name switch
            {
                nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(new Dictionary<Guid, ApplicationUser>
                {
                    [first] = new() { Id = first, FullName = "Zeta Student" },
                    [second] = new() { Id = second, FullName = "Alpha Student" },
                }),
                nameof(IUserDisplayQueries.LoadStudyGroupNamesAsync) => Task.FromResult(new Dictionary<Guid, string>()),
                _ => throw new InvalidOperationException(method.Name),
            });
        SupervisorProgressService service = new(db, null!, null!, users, new DefenceSessionMilestoneService(), null!);
        var page = await service.GetPageAsync(supervisor, null);
        Assert.Equal(latest, page.SessionId);
        Assert.Equal(new[] { "Alpha Student", "Zeta Student" }, page.Students.Select(s => s.StudentFullName));
    }
}
