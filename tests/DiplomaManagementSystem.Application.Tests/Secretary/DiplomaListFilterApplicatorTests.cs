using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class DiplomaListFilterApplicatorTests
{
    [Fact]
    public void Apply_WhenAwaitingCorrection_KeepsOnlyReturnedWorks()
    {
        Diploma waiting = CreateDiploma(awaitingCorrection: true);
        Diploma reviewing = CreateDiploma(awaitingCorrection: false);
        DiplomaListFilterDto filter = new(
            null,
            AdmissionStep.FormattingReview,
            null,
            null,
            null,
            null,
            AwaitingAdmissionCorrection: true);

        Diploma[] result = DiplomaListFilterApplicator
            .Apply([waiting, reviewing], filter, new Dictionary<Guid, ApplicationUser>())
            .ToArray();

        Diploma item = Assert.Single(result);
        Assert.Equal(waiting.Id, item.Id);
    }

    [Fact]
    public void Apply_FiltersPeopleAndMissingAssignments()
    {
        Guid supervisor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        Diploma matching = CreateDiploma(false);
        matching.SupervisorId = supervisor;
        matching.ReviewerId = reviewer;
        Diploma other = CreateDiploma(false);
        other.SupervisorId = supervisor;
        DiplomaListFilterDto filter = new(null, null, null, null, null, null,
            SupervisorId: supervisor, ReviewerId: reviewer);

        Assert.Same(matching, Assert.Single(DiplomaListFilterApplicator.Apply(
            [matching, other], filter, new Dictionary<Guid, ApplicationUser>())));
    }

    [Fact]
    public void Apply_SearchMatchesEmailAndSkipsMissingUsers()
    {
        Diploma matching = CreateDiploma(false);
        Diploma missing = CreateDiploma(false);
        Dictionary<Guid, ApplicationUser> users = new()
        {
            [matching.StudentId] = new ApplicationUser { FullName = "Test Student", Email = "sample@test.local" },
        };
        DiplomaListFilterDto filter = new(null, null, null, null, null, " SAMPLE@ ");

        Assert.Same(matching, Assert.Single(DiplomaListFilterApplicator.Apply([matching, missing], filter, users)));
    }

    [Fact]
    public void Apply_TopicFilterRequiresKnownLatestStatus()
    {
        Diploma known = CreateDiploma(false);
        Diploma unknown = CreateDiploma(false);
        DiplomaListFilterDto filter = new(null, null, null, null, null, null,
            TopicVersionStatus: TopicVersionStatus.Approved);
        Dictionary<Guid, TopicVersionStatus> statuses = new() { [known.Id] = TopicVersionStatus.Approved };

        Assert.Same(known, Assert.Single(DiplomaListFilterApplicator.Apply(
            [known, unknown], filter, new Dictionary<Guid, ApplicationUser>(), statuses)));
        Assert.Empty(DiplomaListFilterApplicator.Apply(
            [known], filter, new Dictionary<Guid, ApplicationUser>()));
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_ReviewerAssignmentSeparatesAssignedAndUnassigned(bool assigned)
    {
        Diploma assignedWork = CreateDiploma(false);
        assignedWork.ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned;
        Diploma unassignedWork = CreateDiploma(false);
        unassignedWork.ReviewAssignmentStatus = ReviewAssignmentStatus.NotAssigned;
        DiplomaListFilterDto filter = new(null, null, null, null, null, null, HasReviewerAssigned: assigned);

        Diploma result = Assert.Single(DiplomaListFilterApplicator.Apply(
            [assignedWork, unassignedWork], filter, new Dictionary<Guid, ApplicationUser>()));
        Assert.Same(assigned ? assignedWork : unassignedWork, result);
    }

    [Fact]
    public void Apply_SortsByReviewerInDescendingOrder()
    {
        Guid firstReviewer = Guid.NewGuid();
        Guid secondReviewer = Guid.NewGuid();
        Diploma first = CreateDiploma(false);
        first.ReviewerId = firstReviewer;
        Diploma second = CreateDiploma(false);
        second.ReviewerId = secondReviewer;
        Dictionary<Guid, ApplicationUser> users = new()
        {
            [firstReviewer] = new ApplicationUser { FullName = "Alpha Reviewer" },
            [secondReviewer] = new ApplicationUser { FullName = "Zulu Reviewer" },
        };
        DiplomaListFilterDto filter = new(null, null, null, null, null, null, Sort: "reviewer", Descending: true);

        Assert.Equal(new[] { second.Id, first.Id },
            DiplomaListFilterApplicator.Apply([first, second], filter, users).Select(d => d.Id));
    }
    private static Diploma CreateDiploma(bool awaitingCorrection) => new()
    {
        Id = Guid.NewGuid(),
        StudentId = Guid.NewGuid(),
        LifecycleStatus = DiplomaLifecycleStatus.DocumentsInProgress,
        CurrentAdmissionStep = AdmissionStep.FormattingReview,
        AwaitingAdmissionCorrection = awaitingCorrection,
    };
}
