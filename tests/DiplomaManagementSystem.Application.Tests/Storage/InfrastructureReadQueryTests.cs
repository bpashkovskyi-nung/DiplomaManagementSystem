using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Storage;

public sealed class InfrastructureReadQueryTests
{
    [Fact]
    public async Task StudyGroups_OnlyReturnsRequestedSessionInNameOrder()
    {
        await using ApplicationDbContext db = Create();
        Guid session = Guid.NewGuid();
        Guid first = Guid.NewGuid();
        db.StudyGroups.AddRange(
            new StudyGroup { Id = Guid.NewGuid(), DefenceSessionId = session, Name = "Б" },
            new StudyGroup { Id = first, DefenceSessionId = session, Name = "А", Course = 2 },
            new StudyGroup { Id = Guid.NewGuid(), DefenceSessionId = Guid.NewGuid(), Name = "Інша" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ChangeTracker.Clear();
        StudyGroupQueries queries = new(db);

        var groups = await queries.ListOptionsForSessionAsync(session, TestContext.Current.CancellationToken);

        Assert.Equal(new[] { "А", "Б" }, groups.Select(g => g.Name));
        Assert.Equal(2, groups[0].Course);
        Assert.Equal("А", await queries.GetNameAsync(first, TestContext.Current.CancellationToken));
        Assert.Null(await queries.GetNameAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task ReviewerLimit_RequiresBothGroupAndEmployee()
    {
        await using ApplicationDbContext db = Create();
        Guid group = Guid.NewGuid();
        Guid employee = Guid.NewGuid();
        db.EmployeeGroupWorkloadLimits.AddRange(
            new EmployeeGroupWorkloadLimit { Id = Guid.NewGuid(), StudyGroupId = group, EmployeeId = employee, MaxReviewerStudents = 3 },
            new EmployeeGroupWorkloadLimit { Id = Guid.NewGuid(), StudyGroupId = Guid.NewGuid(), EmployeeId = employee, MaxReviewerStudents = 9 },
            new EmployeeGroupWorkloadLimit { Id = Guid.NewGuid(), StudyGroupId = group, EmployeeId = Guid.NewGuid(), MaxReviewerStudents = 8 });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ChangeTracker.Clear();
        EmployeeWorkloadLimitQueries queries = new(db);

        Assert.Equal(3, await queries.GetReviewerLimitAsync(group, employee, TestContext.Current.CancellationToken));
        Assert.Null(await queries.GetReviewerLimitAsync(Guid.NewGuid(), employee, TestContext.Current.CancellationToken));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task FindWritable_RequiresMatchingDiplomaAndReturnsTrackedInstance()
    {
        await using ApplicationDbContext db = Create();
        Guid diploma = Guid.NewGuid();
        Guid id = Guid.NewGuid();
        db.DiplomaAdmissionStepAttempts.Add(new DiplomaAdmissionStepAttempt { Id = id, DiplomaId = diploma });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ChangeTracker.Clear();
        AdmissionStepQueries queries = new(db);

        Assert.Null(await queries.FindWritableAsync(Guid.NewGuid(), id, TestContext.Current.CancellationToken));
        var found = await queries.FindWritableAsync(diploma, id, TestContext.Current.CancellationToken);
        Assert.NotNull(found);
        Assert.Same(found, await queries.FindWritableAsync(diploma, id, TestContext.Current.CancellationToken));
        Assert.Equal(EntityState.Unchanged, db.Entry(found).State);
    }

    private static ApplicationDbContext Create() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
}
