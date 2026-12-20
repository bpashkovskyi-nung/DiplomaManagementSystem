using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Infrastructure;

public sealed class DiplomaQueryScopeTests
{
    [Fact]
    public async Task ReviewerQueue_OnlyAssignedCurrentUncorrectedActiveDiplomas()
    {
        using ApplicationDbContext db = CreateContext();
        Guid reviewer = Guid.NewGuid();
        DefenceSession active = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Active };
        DefenceSession archived = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Archived };
        Diploma valid = CreateDiploma(active, Guid.NewGuid(), SupervisorAssignmentStatus.Confirmed);
        valid.ReviewerId = reviewer;
        valid.ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned;
        valid.LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.ExternalReview);
        Diploma correction = CreateDiploma(active, Guid.NewGuid(), SupervisorAssignmentStatus.Confirmed);
        correction.ReviewerId = reviewer;
        correction.ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned;
        correction.LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.ExternalReview);
        correction.LifecycleStatus = AdmissionStatusMapping.ToStatus(correction.CurrentAdmissionStep!.Value, true);
        Diploma old = CreateDiploma(archived, Guid.NewGuid(), SupervisorAssignmentStatus.Confirmed);
        old.ReviewerId = reviewer;
        old.ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned;
        old.LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.ExternalReview);
        db.Diplomas.AddRange(valid, correction, old);
        await db.SaveChangesAsync();

        Assert.Equal(valid.Id, Assert.Single(await new DiplomaQueries(db).ListReviewerQueueAsync(reviewer)).Id);
    }

    [Fact]
    public async Task DashboardStates_UsesLatestTopicWithinSession()
    {
        using ApplicationDbContext db = CreateContext();
        DefenceSession session = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Active };
        Diploma diploma = CreateDiploma(session, Guid.NewGuid(), SupervisorAssignmentStatus.Confirmed);
        db.Diplomas.Add(diploma);
        db.DiplomaTopicVersions.AddRange(
            new DiplomaTopicVersion { Id = Guid.NewGuid(), DiplomaId = diploma.Id, VersionNumber = 1, Status = TopicVersionStatus.Approved },
            new DiplomaTopicVersion { Id = Guid.NewGuid(), DiplomaId = diploma.Id, VersionNumber = 2, Status = TopicVersionStatus.PendingHead });
        await db.SaveChangesAsync();
        DiplomaQueries queries = new(db);

        Assert.True(await queries.HasApprovedTopicAsync(diploma.Id));
        Assert.False(await queries.HasApprovedTopicAsync(Guid.NewGuid()));
        var state = Assert.Single(await queries.ListDashboardStatesForSessionAsync(session.Id));
        Assert.Equal(TopicVersionStatus.PendingHead, state.LatestTopicStatus);
        Assert.Empty(await queries.ListDashboardStatesForSessionAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Lists_RestrictAssignmentsToActiveSessionAndOwner()
    {
        using ApplicationDbContext db = CreateContext();
        Guid owner = Guid.NewGuid();
        DefenceSession active = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Active };
        DefenceSession archived = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Archived };
        Diploma owned = CreateDiploma(active, owner, SupervisorAssignmentStatus.Confirmed);
        Diploma pending = CreateDiploma(active, owner, SupervisorAssignmentStatus.Pending);
        Diploma old = CreateDiploma(archived, owner, SupervisorAssignmentStatus.Confirmed);
        Diploma foreign = CreateDiploma(active, Guid.NewGuid(), SupervisorAssignmentStatus.Confirmed);
        db.Diplomas.AddRange(owned, pending, old, foreign);
        await db.SaveChangesAsync();
        DiplomaQueries queries = new(db);

        Assert.Equal(owned.Id, Assert.Single(await queries.ListForSupervisorReadAsync(owner)).Id);
        Assert.Equal(pending.Id, Assert.Single(await queries.ListPendingSupervisorStudentsAsync(owner)).Id);
        Assert.Null(await queries.FindForSupervisorReadAsync(owner, foreign.Id));
        Assert.Null(await queries.FindForSupervisorReadAsync(owner, old.Id));
        Assert.Equal(owned.Id, (await queries.FindForSupervisorReadAsync(owner, owned.Id))?.Id);
    }

    [Fact]
    public async Task FindWritableAsync_CombinedCriteria_RejectsMismatchedScope()
    {
        using ApplicationDbContext db = CreateContext();
        Guid owner = Guid.NewGuid();
        DefenceSession session = new() { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Active };
        Diploma diploma = CreateDiploma(session, owner, SupervisorAssignmentStatus.Confirmed);
        db.Diplomas.Add(diploma);
        await db.SaveChangesAsync();
        DiplomaQueries queries = new(db);

        Assert.Null(await queries.FindDetailsReadAsync(Guid.NewGuid(), diploma.Id));
        Assert.Equal(diploma.Id, (await queries.FindDetailsReadAsync(session.Id, diploma.Id))?.Id);
        Assert.Null(await queries.FindWritableAsync(new(diploma.Id, StudentId: Guid.NewGuid())));
        Assert.Null(await queries.FindWritableAsync(new(diploma.Id, SupervisorId: Guid.NewGuid())));
        Assert.Null(await queries.FindWritableAsync(new(diploma.Id, SessionId: Guid.NewGuid())));
        Assert.Equal(diploma.Id, (await queries.FindWritableAsync(new(diploma.Id, SupervisorId: owner)))?.Id);
    }

    private static ApplicationDbContext CreateContext() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static Diploma CreateDiploma(DefenceSession session, Guid supervisor, SupervisorAssignmentStatus status) =>
        new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = status,
            DefenceSessionId = session.Id,
            DefenceSession = session,
        };
}
