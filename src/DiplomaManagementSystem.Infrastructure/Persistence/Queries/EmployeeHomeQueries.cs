using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Infrastructure.Persistence.Queries;

internal sealed class EmployeeHomeQueries(ApplicationDbContext dbContext) : IEmployeeHomeQueries
{
    public Task<int> CountPendingSupervisorStudentsAsync(Guid supervisorId, CancellationToken cancellationToken = default)
    {
        return dbContext.Diplomas
            .AsNoTracking()
            .CountAsync(
                diploma => diploma.SupervisorId == supervisorId
                           && diploma.SupervisorAssignmentStatus == SupervisorAssignmentStatus.Pending
                           && diploma.DefenceSession.Status == DefenceSessionStatus.Active,
                cancellationToken);
    }

    public Task<int> CountPendingSupervisorTopicsAsync(Guid supervisorId, CancellationToken cancellationToken = default)
    {
        return dbContext.DiplomaTopicVersions
            .AsNoTracking()
            .CountAsync(
                version => version.Status == TopicVersionStatus.PendingSupervisor
                           && version.Diploma.SupervisorId == supervisorId
                           && version.Diploma.DefenceSession.Status == DefenceSessionStatus.Active,
                cancellationToken);
    }

    public Task<bool> HasAnySupervisorDiplomasAsync(
        Guid supervisorId,
        Guid? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Diplomas
            .AsNoTracking()
            .AnyAsync(
                diploma => diploma.SupervisorId == supervisorId
                           && (departmentId == null || diploma.DefenceSession.DepartmentId == departmentId),
                cancellationToken);
    }

    public Task<int> CountPendingHeadTopicsAsync(
        IReadOnlyCollection<Guid> sessionIds,
        CancellationToken cancellationToken = default)
    {
        if (sessionIds.Count == 0)
        {
            return Task.FromResult(0);
        }

        return dbContext.DiplomaTopicVersions
            .AsNoTracking()
            .CountAsync(
                version => version.Status == TopicVersionStatus.PendingHead
                           && sessionIds.Contains(version.Diploma.DefenceSessionId),
                cancellationToken);
    }

    public Task<int> CountPendingSupervisorFeedbackAsync(Guid supervisorId, CancellationToken cancellationToken = default)
    {
        return dbContext.Diplomas
            .AsNoTracking()
            .CountAsync(
                diploma => diploma.SupervisorId == supervisorId
                           && diploma.CurrentAdmissionStep == AdmissionStep.SupervisorFeedback
                           && !diploma.AwaitingAdmissionCorrection,
                cancellationToken);
    }

    public Task<int> CountPendingReviewerAssignmentsAsync(Guid reviewerId, CancellationToken cancellationToken = default)
    {
        return dbContext.Diplomas
            .AsNoTracking()
            .CountAsync(
                diploma => diploma.ReviewerId == reviewerId
                           && diploma.ReviewAssignmentStatus == ReviewAssignmentStatus.Assigned
                           && diploma.CurrentAdmissionStep == AdmissionStep.ExternalReview
                           && !diploma.AwaitingAdmissionCorrection
                           && diploma.DefenceSession.Status == DefenceSessionStatus.Active
                           && diploma.AdmissionStepAttempts
                               .Where(attempt => attempt.Step == AdmissionStep.ExternalReview)
                               .OrderByDescending(attempt => attempt.AttemptNumber)
                               .ThenByDescending(attempt => attempt.RecordedAt)
                               .Select(attempt => (CheckpointOutcome?)attempt.Outcome)
                               .FirstOrDefault() != CheckpointOutcome.Approved,
                cancellationToken);
    }

    public Task<bool> HasAnyReviewerDiplomasAsync(
        Guid reviewerId,
        Guid? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Diplomas
            .AsNoTracking()
            .AnyAsync(
                diploma => diploma.ReviewerId == reviewerId
                           && (departmentId == null || diploma.DefenceSession.DepartmentId == departmentId),
                cancellationToken);
    }

    public Task<int> CountPendingAntiPlagiarismAsync(
        IReadOnlyCollection<Guid> sessionIds,
        CancellationToken cancellationToken = default)
    {
        if (sessionIds.Count == 0)
        {
            return Task.FromResult(0);
        }

        return dbContext.Diplomas
            .AsNoTracking()
            .CountAsync(
                diploma => sessionIds.Contains(diploma.DefenceSessionId)
                           && diploma.CurrentAdmissionStep == AdmissionStep.AntiPlagiarismClearance
                           && !diploma.AwaitingAdmissionCorrection,
                cancellationToken);
    }

    public Task<int> CountPendingFormattingReviewAsync(
        IReadOnlyCollection<Guid> sessionIds,
        CancellationToken cancellationToken = default)
    {
        if (sessionIds.Count == 0)
        {
            return Task.FromResult(0);
        }

        return dbContext.Diplomas
            .AsNoTracking()
            .CountAsync(
                diploma => sessionIds.Contains(diploma.DefenceSessionId)
                           && diploma.CurrentAdmissionStep == AdmissionStep.FormattingReview
                           && !diploma.AwaitingAdmissionCorrection,
                cancellationToken);
    }
}
