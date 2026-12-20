using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Infrastructure;

public sealed class EmployeeHomeReviewerHistoryTests
{
    [Fact]
    public async Task CountPendingReviewerAssignmentsAsync_UsesLatestAttemptAndActiveOwner()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid reviewer = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        DefenceSession active = new() { Id = Guid.NewGuid(), DepartmentId = department, Status = DefenceSessionStatus.Active };
        DefenceSession archived = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Archived };
        Diploma pending = Create(active, reviewer, false);
        Diploma completed = Create(active, reviewer, false);
        completed.AdmissionStepAttempts =
        [
            new DiplomaAdmissionStepAttempt { Id = Guid.NewGuid(), Step = AdmissionStep.ExternalReview, AttemptNumber = 1, Outcome = CheckpointOutcome.NotApproved },
            new DiplomaAdmissionStepAttempt { Id = Guid.NewGuid(), Step = AdmissionStep.ExternalReview, AttemptNumber = 2, Outcome = CheckpointOutcome.Approved }
        ];
        Diploma correction = Create(active, reviewer, true);
        Diploma old = Create(archived, reviewer, false);
        Diploma other = Create(active, Guid.NewGuid(), false);
        db.Diplomas.AddRange(pending, completed, correction, old, other);
        await db.SaveChangesAsync();
        EmployeeHomeQueries queries = new(db);

        Assert.Equal(1, await queries.CountPendingReviewerAssignmentsAsync(reviewer));
        Assert.True(await queries.HasAnyReviewerDiplomasAsync(reviewer, department));
        Assert.False(await queries.HasAnyReviewerDiplomasAsync(reviewer, Guid.NewGuid()));
    }

    private static Diploma Create(DefenceSession session, Guid reviewer, bool correction) => new()
    {
        Id = Guid.NewGuid(),
        DefenceSessionId = session.Id,
        DefenceSession = session,
        ReviewerId = reviewer,
        ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned,
        LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.ExternalReview, correction),
    };
}
