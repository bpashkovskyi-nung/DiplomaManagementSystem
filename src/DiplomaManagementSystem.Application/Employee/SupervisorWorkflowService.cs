using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;

namespace DiplomaManagementSystem.Application.Employee;

internal sealed class SupervisorWorkflowService(
    IApplicationDbContext dbContext,
    IDiplomaQueries diplomaQueries,
    ITopicVersionQueries topicVersionQueries,
    IAdmissionStepQueries admissionStepQueries,
    IUserDisplayQueries userDisplayQueries,
    IArchiveGuard archiveGuard,
    IDiplomaAuthorizationService diplomaAuthorizationService,
    IEmployeeWorkloadLimitService employeeWorkloadLimitService,
    SupervisorConfirmationService supervisorConfirmationService,
    TopicReviewService topicReviewService,
    DiplomaTopicService diplomaTopicService,
    DiplomaLifecycleService diplomaLifecycleService,
    IAuditLogWriter auditLogWriter,
    IDiplomaStatusNotificationPublisher notificationPublisher) : ISupervisorWorkflowService
{
    public async Task<IReadOnlyList<PendingStudentDto>> GetPendingStudentsAsync(
        Guid supervisorId,
        CancellationToken cancellationToken = default)
    {
        List<Diploma> diplomas = await diplomaQueries.ListPendingSupervisorStudentsAsync(
            supervisorId,
            cancellationToken);

        return await EmployeeDiplomaListProjection.MapPendingStudentsAsync(
            userDisplayQueries,
            employeeWorkloadLimitService,
            supervisorId,
            diplomas,
            cancellationToken);
    }

    public async Task ConfirmStudentAsync(
        Guid supervisorId,
        Guid diplomaId,
        CancellationToken cancellationToken = default)
    {
        Diploma diploma;
        List<DiplomaStatusNotification> overflowNotifications;
        await using (IApplicationDbTransaction transaction = await dbContext.BeginTransactionAsync(cancellationToken))
        {
            await WorkloadAssignmentLock.AcquireAsync(dbContext, diplomaId, cancellationToken);
            await diplomaAuthorizationService.EnsureCanPerformAsync(
                supervisorId,
                diplomaId,
                DiplomaAction.ConfirmSupervisor,
                cancellationToken);

            diploma = await RequireWritableDiplomaAsync(diplomaId, cancellationToken);
            DefenceSession session = diploma.DefenceSession;

            await employeeWorkloadLimitService.EnsureCanAssignSupervisorAsync(
                supervisorId,
                diploma.Id,
                cancellationToken);

            supervisorConfirmationService.Confirm(diploma, session, supervisorId);
            await DiplomaLifecycleHelper.RecalculateAsync(
                admissionStepQueries,
                topicVersionQueries,
                diplomaLifecycleService,
                diploma,
                cancellationToken);
            await auditLogWriter.WriteAsync(
                new AuditLogEntry(
                    supervisorId,
                    nameof(Diploma),
                    diploma.Id,
                    "ConfirmSupervisor",
                    "SupervisorAssignmentStatus=Pending",
                    $"SupervisorAssignmentStatus={diploma.SupervisorAssignmentStatus}",
                    diploma.DefenceSessionId),
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            overflowNotifications = await AutoRejectOverflowPendingAsync(supervisorId, diploma, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        await notificationPublisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.SupervisorConfirmed,
                diploma.Id,
                diploma.DefenceSessionId,
                diploma.StudentId,
                SupervisorId: diploma.SupervisorId),
            cancellationToken);

        foreach (DiplomaStatusNotification notification in overflowNotifications)
        {
            await notificationPublisher.PublishAsync(notification, cancellationToken);
        }
    }

    private async Task<List<DiplomaStatusNotification>> AutoRejectOverflowPendingAsync(
        Guid supervisorId,
        Diploma confirmedDiploma,
        CancellationToken cancellationToken)
    {
        Guid? studyGroupId = await employeeWorkloadLimitService.GetStudyGroupIdForDiplomaAsync(
            confirmedDiploma.Id,
            cancellationToken);
        if (!studyGroupId.HasValue)
        {
            return [];
        }

        if (!await employeeWorkloadLimitService.IsSupervisorLimitFullAsync(
                studyGroupId.Value,
                supervisorId,
                cancellationToken))
        {
            return [];
        }

        List<Diploma> overflow = await diplomaQueries.ListPendingSupervisorStudentsForStudyGroupWritableAsync(
            supervisorId,
            studyGroupId.Value,
            confirmedDiploma.Id,
            cancellationToken);

        if (overflow.Count == 0)
        {
            return [];
        }

        foreach (Diploma pending in overflow)
        {
            archiveGuard.EnsureWritable(pending.DefenceSession);
            supervisorConfirmationService.Reject(pending, pending.DefenceSession, supervisorId);

            dbContext.DiplomaComments.Add(new DiplomaComment
            {
                Id = Guid.NewGuid(),
                DiplomaId = pending.Id,
                AuthorId = supervisorId,
                Body = EmployeeWorkloadLimitMessages.SupervisorAutoRejectedDueToLimit,
                CreatedAt = DateTimeOffset.UtcNow,
            });

            await DiplomaLifecycleHelper.RecalculateAsync(
                admissionStepQueries,
                topicVersionQueries,
                diplomaLifecycleService,
                pending,
                cancellationToken);

            await auditLogWriter.WriteAsync(
                new AuditLogEntry(
                    supervisorId,
                    nameof(Diploma),
                    pending.Id,
                    "AutoRejectSupervisorOverflow",
                    "SupervisorAssignmentStatus=Pending",
                    $"SupervisorAssignmentStatus={pending.SupervisorAssignmentStatus};Reason=SupervisorLimitReached",
                    pending.DefenceSessionId),
                cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return overflow.Select(pending => new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.SupervisorRejected,
            pending.Id,
            pending.DefenceSessionId,
            pending.StudentId,
            SupervisorId: supervisorId,
            Detail: EmployeeWorkloadLimitMessages.SupervisorAutoRejectedDueToLimit)).ToList();
    }

    public async Task RejectStudentAsync(
        Guid supervisorId,
        SupervisorActionDto request,
        CancellationToken cancellationToken = default)
    {
        await diplomaAuthorizationService.EnsureCanPerformAsync(
            supervisorId,
            request.DiplomaId,
            DiplomaAction.RejectSupervisor,
            cancellationToken);

        Diploma diploma = await RequireWritableDiplomaAsync(request.DiplomaId, cancellationToken);
        DefenceSession session = diploma.DefenceSession;

        supervisorConfirmationService.Reject(diploma, session, supervisorId);

        if (!string.IsNullOrWhiteSpace(request.Comment))
        {
            dbContext.DiplomaComments.Add(new DiplomaComment
            {
                Id = Guid.NewGuid(),
                DiplomaId = diploma.Id,
                AuthorId = supervisorId,
                Body = request.Comment.Trim(),
                CreatedAt = DateTimeOffset.UtcNow,
            });
        }

        await DiplomaLifecycleHelper.RecalculateAsync(
            admissionStepQueries,
            topicVersionQueries,
            diplomaLifecycleService,
            diploma,
            cancellationToken);
        await auditLogWriter.WriteAsync(
            new AuditLogEntry(
                supervisorId,
                nameof(Diploma),
                diploma.Id,
                "RejectSupervisor",
                "SupervisorAssignmentStatus=Pending",
                $"SupervisorAssignmentStatus={diploma.SupervisorAssignmentStatus};Comment={request.Comment}",
                diploma.DefenceSessionId),
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        await notificationPublisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.SupervisorRejected,
                diploma.Id,
                diploma.DefenceSessionId,
                diploma.StudentId,
                Detail: request.Comment),
            cancellationToken);
    }

    public async Task<IReadOnlyList<TopicReviewItemDto>> GetTopicReviewsAsync(
        Guid supervisorId,
        CancellationToken cancellationToken = default)
    {
        List<DiplomaTopicVersion> versions = await topicVersionQueries.ListPendingSupervisorReviewAsync(
            supervisorId,
            cancellationToken);

        return await EmployeeDiplomaListProjection.MapTopicReviewItemsAsync(
            userDisplayQueries,
            versions,
            cancellationToken);
    }

    public async Task ApproveTopicAsync(
        Guid supervisorId,
        ApproveTopicDto request,
        CancellationToken cancellationToken = default)
    {
        await diplomaAuthorizationService.EnsureCanPerformOnTopicVersionAsync(
            supervisorId,
            request.VersionId,
            DiplomaAction.ApproveTopicAsSupervisor,
            cancellationToken);

        DiplomaTopicVersion version = await RequireWritableTopicVersionAsync(
            request.VersionId,
            TopicVersionStatus.PendingSupervisor,
            cancellationToken);

        topicReviewService.SupervisorApprove(version, supervisorId);
        AddApprovalCommentIfPresent(version.Diploma, supervisorId, request.Comment);
        await DiplomaLifecycleHelper.RecalculateAsync(
            admissionStepQueries,
            topicVersionQueries,
            diplomaLifecycleService,
            version.Diploma,
            cancellationToken);
        await auditLogWriter.WriteAsync(
            new AuditLogEntry(
                supervisorId,
                nameof(DiplomaTopicVersion),
                version.Id,
                "ApproveTopicAsSupervisor",
                "TopicVersionStatus=PendingSupervisor",
                $"TopicVersionStatus={version.Status}",
                version.Diploma.DefenceSessionId),
            cancellationToken);
        version.Diploma.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        await notificationPublisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.TopicApprovedBySupervisor,
                version.Diploma.Id,
                version.Diploma.DefenceSessionId,
                version.Diploma.StudentId,
                SupervisorId: version.Diploma.SupervisorId,
                TopicTitle: version.Title),
            cancellationToken);
    }

    public async Task RejectTopicAsync(
        Guid supervisorId,
        ReviewTopicDto request,
        CancellationToken cancellationToken = default)
    {
        await diplomaAuthorizationService.EnsureCanPerformOnTopicVersionAsync(
            supervisorId,
            request.VersionId,
            DiplomaAction.RejectTopicAsSupervisor,
            cancellationToken);

        DiplomaTopicVersion version = await RequireWritableTopicVersionAsync(
            request.VersionId,
            TopicVersionStatus.PendingSupervisor,
            cancellationToken);

        topicReviewService.SupervisorReject(version, supervisorId, request.RejectionReason!);
        await DiplomaLifecycleHelper.RecalculateAsync(
            admissionStepQueries,
            topicVersionQueries,
            diplomaLifecycleService,
            version.Diploma,
            cancellationToken);
        await auditLogWriter.WriteAsync(
            new AuditLogEntry(
                supervisorId,
                nameof(DiplomaTopicVersion),
                version.Id,
                "RejectTopicAsSupervisor",
                "TopicVersionStatus=PendingSupervisor",
                $"TopicVersionStatus={version.Status};Reason={request.RejectionReason}",
                version.Diploma.DefenceSessionId),
            cancellationToken);
        version.Diploma.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        await notificationPublisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.TopicRejectedBySupervisor,
                version.Diploma.Id,
                version.Diploma.DefenceSessionId,
                version.Diploma.StudentId,
                SupervisorId: version.Diploma.SupervisorId,
                TopicTitle: version.Title,
                Detail: request.RejectionReason),
            cancellationToken);
    }

    public async Task SubmitTopicForStudentAsync(
        Guid supervisorId,
        SubmitTopicForStudentDto request,
        CancellationToken cancellationToken = default)
    {
        await diplomaAuthorizationService.EnsureCanPerformAsync(
            supervisorId,
            request.DiplomaId,
            DiplomaAction.ApproveTopicAsSupervisor,
            cancellationToken);

        Diploma diploma = await RequireWritableDiplomaAsync(request.DiplomaId, cancellationToken);
        if (diploma.SupervisorAssignmentStatus != SupervisorAssignmentStatus.Confirmed
            || diploma.SupervisorId != supervisorId)
        {
            throw new DomainException("Тему може подати лише підтверджений керівник цього студента.");
        }

        List<DiplomaTopicVersion> versions = await topicVersionQueries.ListForDiplomaWritableAsync(
            diploma.Id,
            cancellationToken);
        diplomaTopicService.EnsureSupervisorCanSubmitNewVersion(versions);
        diplomaTopicService.SupersedeOpenVersion(versions);

        int nextVersion = diplomaTopicService.GetNextVersionNumber(versions);
        DiplomaTopicVersion newVersion = diplomaTopicService.CreateSupervisorVersion(
            diploma.Id,
            request.Title,
            nextVersion,
            supervisorId);
        dbContext.DiplomaTopicVersions.Add(newVersion);

        List<DiplomaAdmissionStepAttempt> attempts = await admissionStepQueries.ListForDiplomaAsync(
            diploma.Id,
            cancellationToken);
        diploma.LifecycleStatus = diplomaLifecycleService.Recalculate(diploma, newVersion, attempts);
        diploma.UpdatedAt = DateTimeOffset.UtcNow;

        await auditLogWriter.WriteAsync(
            new AuditLogEntry(
                supervisorId,
                nameof(DiplomaTopicVersion),
                newVersion.Id,
                "SubmitTopicAsSupervisor",
                null,
                $"DiplomaId={diploma.Id};Title={newVersion.Title};Version={newVersion.VersionNumber}",
                diploma.DefenceSessionId),
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        await notificationPublisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.TopicApprovedBySupervisor,
                diploma.Id,
                diploma.DefenceSessionId,
                diploma.StudentId,
                SupervisorId: diploma.SupervisorId,
                TopicTitle: newVersion.Title),
            cancellationToken);
    }

    private async Task<Diploma> RequireWritableDiplomaAsync(Guid diplomaId, CancellationToken cancellationToken)
    {
        Diploma? diploma = await diplomaQueries.FindWritableAsync(
            new DiplomaWritableCriteria(diplomaId),
            cancellationToken);

        if (diploma is null)
        {
            throw new DomainException(AuthorizationMessages.DiplomaNotFound);
        }

        archiveGuard.EnsureWritable(diploma.DefenceSession);
        return diploma;
    }

    private async Task<DiplomaTopicVersion> RequireWritableTopicVersionAsync(
        Guid versionId,
        TopicVersionStatus expectedStatus,
        CancellationToken cancellationToken)
    {
        DiplomaTopicVersion? version = await topicVersionQueries.FindWritableAsync(versionId, cancellationToken);

        if (version is null)
        {
            throw new DomainException(AuthorizationMessages.TopicVersionNotFound);
        }

        archiveGuard.EnsureWritable(version.Diploma.DefenceSession);

        if (version.Status != expectedStatus)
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
