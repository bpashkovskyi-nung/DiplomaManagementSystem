using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class PendingSupervisorGroupScopeTests
{
    [Fact]
    public async Task WritablePending_ExcludesOtherGroupsAndConfirmedAndCurrent()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid group = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        db.DefenceSessions.Add(new DefenceSession { Id = session, Status = DefenceSessionStatus.Active });
        Diploma Add(Guid groupId, SupervisorAssignmentStatus status)
        {
            Guid student = Guid.NewGuid();
            db.Users.Add(new ApplicationUser { Id = student, StudyGroupId = groupId });
            Diploma diploma = new()
            {
                Id = Guid.NewGuid(),
                StudentId = student,
                SupervisorId = supervisor,
                SupervisorAssignmentStatus = status,
                DefenceSessionId = session,
            };
            db.Diplomas.Add(diploma);
            return diploma;
        }

        Diploma eligible = Add(group, SupervisorAssignmentStatus.Pending);
        Diploma current = Add(group, SupervisorAssignmentStatus.Pending);
        Add(group, SupervisorAssignmentStatus.Confirmed);
        Add(Guid.NewGuid(), SupervisorAssignmentStatus.Pending);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var result = await new DiplomaQueries(db)
            .ListPendingSupervisorStudentsForStudyGroupWritableAsync(supervisor, group, current.Id);

        Assert.Equal(eligible.Id, Assert.Single(result).Id);
        Assert.Equal(EntityState.Unchanged, db.Entry(result[0]).State);
    }
}
