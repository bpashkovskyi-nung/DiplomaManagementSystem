using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Infrastructure;

public sealed class EmployeeHomeQueryScopeTests
{
    [Fact]
    public async Task PendingQueues_ExcludeOtherOwnersArchivedSessionsAndCorrections()
    {
        using ApplicationDbContext db = new(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid owner = Guid.NewGuid();
        DefenceSession active = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Active };
        DefenceSession archived = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Archived };
        db.Diplomas.AddRange(
            Diploma(active, owner, SupervisorAssignmentStatus.Pending, AdmissionStep.FormattingReview, false),
            Diploma(active, owner, SupervisorAssignmentStatus.Pending, AdmissionStep.FormattingReview, true),
            Diploma(archived, owner, SupervisorAssignmentStatus.Pending, AdmissionStep.FormattingReview, false),
            Diploma(active, Guid.NewGuid(), SupervisorAssignmentStatus.Pending, AdmissionStep.AntiPlagiarismClearance, false));
        await db.SaveChangesAsync();
        EmployeeHomeQueries queries = new(db);

        Assert.Equal(2, await queries.CountPendingSupervisorStudentsAsync(owner));
        Assert.True(await queries.HasAnySupervisorDiplomasAsync(owner));
        Assert.False(await queries.HasAnySupervisorDiplomasAsync(owner, Guid.NewGuid()));
        Assert.Equal(1, await queries.CountPendingFormattingReviewAsync([active.Id]));
        Assert.Equal(1, await queries.CountPendingAntiPlagiarismAsync([active.Id]));
        Assert.Equal(0, await queries.CountPendingFormattingReviewAsync([]));
        Assert.Equal(0, await queries.CountPendingAntiPlagiarismAsync([]));
        Assert.Equal(0, await queries.CountPendingHeadTopicsAsync([]));
    }

    private static Diploma Diploma(DefenceSession session, Guid owner, SupervisorAssignmentStatus status,
        AdmissionStep step, bool correction) => new()
        {
            Id = Guid.NewGuid(),
            DefenceSession = session,
            DefenceSessionId = session.Id,
            SupervisorId = owner,
            SupervisorAssignmentStatus = status,
            LifecycleStatus = AdmissionStatusMapping.ToStatus(step, correction),
        };
}
