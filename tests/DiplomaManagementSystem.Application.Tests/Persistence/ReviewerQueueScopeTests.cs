using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class ReviewerQueueScopeTests
{
    [Fact]
    public async Task ReviewerQueue_RequiresActiveAssignmentAndNoCorrection()
    {
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid reviewer = Guid.NewGuid();
        Diploma eligible = Create(reviewer, DefenceSessionStatus.Active);
        Diploma archived = Create(reviewer, DefenceSessionStatus.Archived);
        Diploma correction = Create(reviewer, DefenceSessionStatus.Active);
        correction.LifecycleStatus = AdmissionStatusMapping.ToStatus(correction.CurrentAdmissionStep!.Value, true);
        Diploma other = Create(Guid.NewGuid(), DefenceSessionStatus.Active);
        Diploma unassigned = Create(reviewer, DefenceSessionStatus.Active);
        unassigned.ReviewAssignmentStatus = ReviewAssignmentStatus.Completed;
        db.Diplomas.AddRange(eligible, archived, correction, other, unassigned);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        DiplomaQueries queries = new(db);
        EmployeeHomeQueries home = new(db);

        Assert.Equal(eligible.Id, Assert.Single(await queries.ListReviewerQueueAsync(reviewer)).Id);
        Assert.Equal(1, await home.CountPendingReviewerAssignmentsAsync(reviewer));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    private static Diploma Create(Guid reviewer, DefenceSessionStatus status)
    {
        Guid session = Guid.NewGuid();
        return new Diploma
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            ReviewerId = reviewer,
            ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned,
            LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.ExternalReview),
            DefenceSessionId = session,
            DefenceSession = new DefenceSession { Id = session, Status = status },
        };
    }
}
