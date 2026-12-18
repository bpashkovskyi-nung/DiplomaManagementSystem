using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class SupervisorProgressScopeTests
{
    [Fact]
    public async Task GetPageAsync_RequestedSessionWithoutAssignedStudents_ReturnsEmptyPage()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid supervisorId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        db.Diplomas.Add(new Diploma
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisorId,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            DefenceSessionId = sessionId,
            DefenceSession = new DefenceSession { Id = sessionId },
        });
        await db.SaveChangesAsync();

        SupervisorProgressService service = new(db, null!, null!, null!, new DefenceSessionMilestoneService(), null!);
        Guid otherSessionId = Guid.NewGuid();
        SupervisorProgressPageDto page = await service.GetPageAsync(supervisorId, otherSessionId);

        Assert.Empty(page.Students);
        Assert.Empty(page.Milestones);
    }
}
