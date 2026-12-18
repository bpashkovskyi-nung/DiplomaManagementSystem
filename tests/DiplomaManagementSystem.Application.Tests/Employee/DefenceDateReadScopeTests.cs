using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DefenceDateReadScopeTests
{
    [Fact]
    public async Task GetFormForStudentAsync_OtherStudent_ReturnsNull()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Diplomas.Add(new Diploma
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Id = Guid.NewGuid() },
        });
        await db.SaveChangesAsync();

        DefenceDateRequestService service = new(db, null!, null!, null!, null!, null!, null!);
        Assert.Null(await service.GetFormForStudentAsync(Guid.NewGuid()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetFormForSupervisorAsync_UnassignedOrUnconfirmed_ReturnsNull(bool confirmed)
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid supervisorId = Guid.NewGuid();
        Guid diplomaId = Guid.NewGuid();
        db.Diplomas.Add(new Diploma
        {
            Id = diplomaId,
            StudentId = Guid.NewGuid(),
            SupervisorId = confirmed ? Guid.NewGuid() : supervisorId,
            SupervisorAssignmentStatus = confirmed ? SupervisorAssignmentStatus.Confirmed : SupervisorAssignmentStatus.Pending,
            DefenceSession = new DefenceSession { Id = Guid.NewGuid() },
        });
        await db.SaveChangesAsync();

        DefenceDateRequestService service = new(db, null!, null!, null!, null!, null!, null!);
        Assert.Null(await service.GetFormForSupervisorAsync(supervisorId, diplomaId));
    }
}
