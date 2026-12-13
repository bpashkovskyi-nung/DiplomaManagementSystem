using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Employee;

internal sealed class DepartmentHeadWorkflowService(
    IApplicationDbContext dbContext,
    IAnnualRoleQueries annualRoleQueries,
    ITopicVersionQueries topicVersionQueries,
    IAdmissionStepQueries admissionStepQueries,
    IUserDisplayQueries userDisplayQueries,
    IArchiveGuard archiveGuard,
    IDiplomaAuthorizationService diplomaAuthorizationService,
    TopicReviewService topicReviewService,
    DiplomaLifecycleService diplomaLifecycleService,
    IAuditLogWriter auditLogWriter,
    IDiplomaStatusNotificationPublisher notificationPublisher) : IDepartmentHeadWorkflowService
{
    private const string MissingLabel = "—";

    public async Task<IReadOnlyList<(Guid SessionId, string Label)>> ListSessionsAsync(
        Guid departmentHeadId,
        CancellationToken cancellationToken = default)
    {
        List<Guid> sessionIds = await annualRoleQueries.GetSessionIdsAsync(
            departmentHeadId,
            AnnualRoleType.DepartmentHead,
            cancellationToken);

        if (sessionIds.Count == 0)
        {
            return [];
        }

        List<DefenceSession> activeSessions = await dbContext.DefenceSessions
            .AsNoTracking()
            .Where(session => sessionIds.Contains(session.Id)
                              && session.Status == DefenceSessionStatus.Active)
            .OrderByDescending(session => session.Year)
            .ThenByDescending(session => session.CreatedAt)
            .ToListAsync(cancellationToken);

        return activeSessions
            .Select(session => (
                session.Id,
                SecretarySessionLabel.Format(session.Year, session.Type, session.Semester)))
            .ToList();
    }

    public async Task<IReadOnlyList<DepartmentHeadStudentOverviewDto>> GetStudentsOverviewAsync(
        Guid departmentHeadId,
        Guid? sessionId = null,
        CancellationToken cancellationToken = default)
    {
        List<Guid> sessionIds = await annualRoleQueries.GetSessionIdsAsync(
            departmentHeadId,
            AnnualRoleType.DepartmentHead,
            cancellationToken);

        if (sessionIds.Count == 0
            || (sessionId.HasValue && !sessionIds.Contains(sessionId.Value)))
        {
            return [];
        }

        List<DefenceSession> activeSessions = await dbContext.DefenceSessions
            .AsNoTracking()
            .Where(session => sessionIds.Contains(session.Id)
                              && session.Status == DefenceSessionStatus.Active
                              && (!sessionId.HasValue || session.Id == sessionId.Value))
            .ToListAsync(cancellationToken);

        if (activeSessions.Count == 0)
        {
            return [];
        }

        HashSet<Guid> activeSessionIds = activeSessions.Select(session => session.Id).ToHashSet();

        List<Diploma> diplomas = await dbContext.Diplomas
            .AsNoTracking()
            .Where(diploma => activeSessionIds.Contains(diploma.DefenceSessionId))
            .ToListAsync(cancellationToken);

        if (diplomas.Count == 0)
        {
            return [];
        }

        HashSet<Guid> studentIds = diplomas.Select(diploma => diploma.StudentId).ToHashSet();
        HashSet<Guid> supervisorIds = diplomas
            .Where(diploma => diploma.SupervisorId.HasValue)
            .Select(diploma => diploma.SupervisorId!.Value)
            .ToHashSet();
        HashSet<Guid> diplomaIds = diplomas.Select(diploma => diploma.Id).ToHashSet();

        Dictionary<Guid, StudentDisplayInfo> studentDisplays =
            await userDisplayQueries.LoadStudentDisplaysAsync(studentIds, cancellationToken);
        Dictionary<Guid, string> supervisorNames =
            await userDisplayQueries.LoadFullNamesAsync(supervisorIds, cancellationToken);

        List<DiplomaTopicVersion> topicVersions = await dbContext.DiplomaTopicVersions
            .AsNoTracking()
            .Where(version => diplomaIds.Contains(version.DiplomaId))
            .ToListAsync(cancellationToken);

        Dictionary<Guid, string> topicTitles = topicVersions
            .GroupBy(version => version.DiplomaId)
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(version => version.VersionNumber).First().Title);

        return diplomas
            .Select(diploma =>
            {
                studentDisplays.TryGetValue(diploma.StudentId, out StudentDisplayInfo? student);
                string? supervisorName = diploma.SupervisorId is Guid supervisorId
                    ? supervisorNames.GetValueOrDefault(supervisorId)
                    : null;
                topicTitles.TryGetValue(diploma.Id, out string? topicTitle);

                return new DepartmentHeadStudentOverviewDto(
                    diploma.Id,
                    student?.FullName ?? MissingLabel,
                    student?.GroupName ?? MissingLabel,
                    supervisorName,
                    topicTitle,
                    diploma.LifecycleStatus,
                    diploma.CurrentAdmissionStep,
                    diploma.AwaitingAdmissionCorrection);
            })
            .OrderBy(item => PersonNameSort.SurnameKey(item.StudentFullName), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.StudentFullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<TopicReviewItemDto>> GetPendingTopicsAsync(
        Guid departmentHeadId,
        CancellationToken cancellationToken = default)
    {
        List<Guid> sessionIds = await annualRoleQueries.GetSessionIdsAsync(
            departmentHeadId,
            AnnualRoleType.DepartmentHead,
            cancellationToken);

        if (sessionIds.Count == 0)
        {
            return [];
        }

        List<DiplomaTopicVersion> versions = await topicVersionQueries.ListPendingHeadReviewAsync(
            sessionIds,
            cancellationToken);

        return await EmployeeDiplomaListProjection.MapTopicReviewItemsAsync(
            userDisplayQueries,
            versions,
            cancellationToken);
    }

    public async Task ApproveTopicAsync(
        Guid departmentHeadId,
        ApproveTopicDto request,
        CancellationToken cancellationToken = default)
    {
        await diplomaAuthorizationService.EnsureCanPerformOnTopicVersionAsync(
            departmentHeadId,
            request.VersionId,
            DiplomaAction.ApproveTopicAsDepartmentHead,
            cancellationToken);

        DiplomaTopicVersion version = await RequireWritableHeadTopicVersionAsync(request.VersionId, cancellationToken);

        topicReviewService.DepartmentHeadApprove(version, departmentHeadId);
        AddApprovalCommentIfPresent(version.Diploma, departmentHeadId, request.Comment);
        await DiplomaLifecycleHelper.RecalculateAsync(
            admissionStepQueries,
            topicVersionQueries,
            diplomaLifecycleService,
            version.Diploma,
            cancellationToken);
        await auditLogWriter.WriteAsync(
            new AuditLogEntry(
                departmentHeadId,
                nameof(DiplomaTopicVersion),
                version.Id,
                "ApproveTopicAsDepartmentHead",
                "TopicVersionStatus=PendingHead",
                $"TopicVersionStatus={version.Status}",
                version.Diploma.DefenceSessionId),
            cancellationToken);
        version.Diploma.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        bool reviewerAssigned = version.Diploma.ReviewAssignmentStatus == ReviewAssignmentStatus.Assigned;
        await notificationPublisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.TopicApprovedByHead,
                version.Diploma.Id,
                version.Diploma.DefenceSessionId,
                version.Diploma.StudentId,
                SupervisorId: version.Diploma.SupervisorId,
                ReviewerId: reviewerAssigned ? version.Diploma.ReviewerId : null,
                TopicTitle: version.Title,
                ReviewerAssigned: reviewerAssigned),
            cancellationToken);
    }

    public async Task RejectTopicAsync(
        Guid departmentHeadId,
        ReviewTopicDto request,
        CancellationToken cancellationToken = default)
    {
        await diplomaAuthorizationService.EnsureCanPerformOnTopicVersionAsync(
            departmentHeadId,
            request.VersionId,
            DiplomaAction.RejectTopicAsDepartmentHead,
            cancellationToken);

        DiplomaTopicVersion version = await RequireWritableHeadTopicVersionAsync(request.VersionId, cancellationToken);

        topicReviewService.DepartmentHeadReject(version, departmentHeadId, request.RejectionReason!);
        await DiplomaLifecycleHelper.RecalculateAsync(
            admissionStepQueries,
            topicVersionQueries,
            diplomaLifecycleService,
            version.Diploma,
            cancellationToken);
        await auditLogWriter.WriteAsync(
            new AuditLogEntry(
                departmentHeadId,
                nameof(DiplomaTopicVersion),
                version.Id,
                "RejectTopicAsDepartmentHead",
                "TopicVersionStatus=PendingHead",
                $"TopicVersionStatus={version.Status};Reason={request.RejectionReason}",
                version.Diploma.DefenceSessionId),
            cancellationToken);
        version.Diploma.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        await notificationPublisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.TopicRejectedByHead,
                version.Diploma.Id,
                version.Diploma.DefenceSessionId,
                version.Diploma.StudentId,
                SupervisorId: version.Diploma.SupervisorId,
                TopicTitle: version.Title,
                Detail: request.RejectionReason),
            cancellationToken);
    }

    private async Task<DiplomaTopicVersion> RequireWritableHeadTopicVersionAsync(
        Guid versionId,
        CancellationToken cancellationToken)
    {
        DiplomaTopicVersion? version = await topicVersionQueries.FindWritableAsync(versionId, cancellationToken);

        if (version is null)
        {
            throw new DomainException(AuthorizationMessages.TopicVersionNotFound);
        }

        archiveGuard.EnsureWritable(version.Diploma.DefenceSession);

        if (version.Status != TopicVersionStatus.PendingHead)
        {
            throw new DomainException(AuthorizationMessages.TopicVersionWrongState);
        }

        return version;
    }

    private void AddApprovalCommentIfPresent(Diploma diploma, Guid authorId, string? comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            return;
        }

        dbContext.DiplomaComments.Add(new DiplomaComment
        {
            Id = Guid.NewGuid(),
            DiplomaId = diploma.Id,
            AuthorId = authorId,
            Body = comment.Trim(),
            CreatedAt = DateTimeOffset.UtcNow,
        });
    }
}
