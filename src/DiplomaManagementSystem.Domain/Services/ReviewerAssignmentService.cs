using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Domain.Services;

public sealed class ReviewerAssignmentService
{
    public void Assign(
        Diploma diploma,
        DefenceSession defenceSession,
        Guid reviewerId,
        IEnumerable<DiplomaAdmissionStepAttempt> attempts)
    {
        ArgumentNullException.ThrowIfNull(diploma);
        ArgumentNullException.ThrowIfNull(defenceSession);
        ArgumentNullException.ThrowIfNull(attempts);

        EnsureSessionWritable(defenceSession);

        if (diploma.AdmissionStatus == DiplomaAdmissionStatus.Admitted)
        {
            throw new DomainException("Cannot assign a reviewer to an admitted diploma.");
        }

        if (diploma.SupervisorAssignmentStatus != SupervisorAssignmentStatus.Confirmed
            || diploma.SupervisorId is null)
        {
            throw new DomainException("Рецензента можна призначити після підтвердження керівника.");
        }

        if (diploma.ReviewAssignmentStatus == ReviewAssignmentStatus.Completed)
        {
            throw new DomainException("Review is already completed.");
        }

        diploma.ReviewerId = reviewerId;
        diploma.ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned;

        if (AdmissionStepSequence.IsReadyForReviewerAssignment(attempts))
        {
            diploma.LifecycleStatus = AdmissionStatusMapping.ToStatus(AdmissionStep.ExternalReview);
        }

        diploma.UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static void EnsureSessionWritable(DefenceSession defenceSession)
    {
        if (defenceSession.Status == DefenceSessionStatus.Archived)
        {
            throw new DomainException("Defence session is archived.");
        }
    }
}
