using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class WorkloadQueryScopeTests
{
    [Fact]
    public async Task Loads_RespectGroupAndExclusionsAndIncludeUnconfiguredReviewers()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid group = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        Guid diplomaId = Guid.NewGuid();
        db.Users.Add(new ApplicationUser { Id = student, StudyGroupId = group });
        db.Diplomas.Add(new Diploma
        {
            Id = diplomaId,
            StudentId = student,
            SupervisorId = supervisor,
            ReviewerId = reviewer,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            DefenceSessionId = Guid.NewGuid(),
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        IEmployeeWorkloadLimitQueries queries = new EmployeeWorkloadLimitQueries(db);

        Assert.Equal(group, await queries.GetStudyGroupIdForDiplomaAsync(diplomaId));
        Assert.Equal(1, await queries.CountConfirmedSupervisorStudentsAsync(group, supervisor));
        Assert.Equal(0, await queries.CountConfirmedSupervisorStudentsAsync(group, supervisor, diplomaId));
        Assert.Equal(0, await queries.CountReviewerAssignmentsAsync(group, reviewer, diplomaId));
        var loads = await queries.GetReviewerLoadsForGroupAsync(group);
        Assert.Equal(1, loads[reviewer].AssignedCount);
        Assert.Null(loads[reviewer].MaxStudents);
        Assert.Empty(await queries.GetReviewerLoadsForGroupAsync(Guid.NewGuid()));
        Assert.Empty(db.ChangeTracker.Entries());
    }
}
