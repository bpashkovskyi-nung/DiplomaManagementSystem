using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class DiplomaFilterIntersectionTests
{
    [Fact]
    public void Apply_StepAndGroup_ExcludesOtherLifecycleAndMissingStudents()
    {
        Guid group = Guid.NewGuid();
        Diploma match = Create(DiplomaLifecycleStatus.DocumentsInProgress);
        Diploma wrongLifecycle = Create(DiplomaLifecycleStatus.ReadyForAdmission);
        Diploma missingStudent = Create(DiplomaLifecycleStatus.DocumentsInProgress);
        Dictionary<Guid, ApplicationUser> users = new()
        {
            [match.StudentId] = new() { StudyGroupId = group },
            [wrongLifecycle.StudentId] = new() { StudyGroupId = group },
        };
        DiplomaListFilterDto filter = new(DiplomaLifecycleStatus.AwaitingFormattingReview, null, null, group, null, Sort: null);

        Assert.Same(match, Assert.Single(DiplomaListFilterApplicator.Apply([match, wrongLifecycle, missingStudent], filter, users)));
    }

    [Fact]
    public void Apply_MissingSupervisorAndCompletedReview_FiltersBothConditions()
    {
        Diploma match = Create(DiplomaLifecycleStatus.DocumentsInProgress);
        match.ReviewAssignmentStatus = ReviewAssignmentStatus.Completed;
        Diploma assigned = Create(DiplomaLifecycleStatus.DocumentsInProgress);
        assigned.ReviewAssignmentStatus = ReviewAssignmentStatus.Completed;
        assigned.SupervisorId = Guid.NewGuid();
        Diploma incomplete = Create(DiplomaLifecycleStatus.DocumentsInProgress);
        DiplomaListFilterDto filter = new(null, null, null, null, null, HasSupervisorId: false, ReviewAssignmentStatus: ReviewAssignmentStatus.Completed);

        Assert.Same(match, Assert.Single(DiplomaListFilterApplicator.Apply(
            [match, assigned, incomplete], filter, new Dictionary<Guid, ApplicationUser>())));
    }

    private static Diploma Create(DiplomaLifecycleStatus status) => new()
    {
        Id = Guid.NewGuid(),
        StudentId = Guid.NewGuid(),

        LifecycleStatus = status == DiplomaLifecycleStatus.DocumentsInProgress
            ? AdmissionStatusMapping.ToStatus(AdmissionStep.FormattingReview)
            : status,
        ReviewAssignmentStatus = ReviewAssignmentStatus.NotAssigned,
    };
}
