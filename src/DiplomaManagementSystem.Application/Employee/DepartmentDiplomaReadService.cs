using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.ReadModels;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Employee;

internal sealed class DepartmentDiplomaReadService(
    IApplicationDbContext dbContext,
    IUserDisplayQueries userDisplayQueries,
    IDiplomaCommentQueries diplomaCommentQueries,
    IDiplomaDocumentService diplomaDocumentService,
    IDepartmentAuthorizationService departmentAuthorization,
    ISecretaryAccessService secretaryAccessService) : IDepartmentDiplomaReadService
{
    public async Task<DepartmentDiplomaTimelineDto?> GetTimelineAsync(
        Guid employeeId,
        Guid diplomaId,
        CancellationToken cancellationToken = default)
    {
        Diploma? diploma = await dbContext.Diplomas
            .AsNoTracking()
            .Include(item => item.DefenceSession)
            .Include(item => item.AdmissionStepAttempts)
            .Include(item => item.TopicVersions)
            .Include(item => item.DefenceDatePreference!)
            .ThenInclude(preference => preference.DefenceDateOption)
            .FirstOrDefaultAsync(item => item.Id == diplomaId, cancellationToken);

        if (diploma is null)
        {
            return null;
        }

        if (!await CanReadAsync(employeeId, diploma, cancellationToken))
        {
            return null;
        }

        HashSet<Guid> userIds = [diploma.StudentId];
        if (diploma.SupervisorId is { } supervisorId)
        {
            userIds.Add(supervisorId);
        }

        if (diploma.ReviewerId is { } reviewerId)
        {
            userIds.Add(reviewerId);
        }

        foreach (DiplomaAdmissionStepAttempt attempt in diploma.AdmissionStepAttempts)
        {
            userIds.Add(attempt.RecordedById);
        }

        foreach (DiplomaTopicVersion version in diploma.TopicVersions)
        {
            if (version.ReviewedById is { } reviewedById)
            {
                userIds.Add(reviewedById);
            }

            if (version.SupervisorReviewedById is { } supervisorReviewedById)
            {
                userIds.Add(supervisorReviewedById);
            }
        }

        Dictionary<Guid, ApplicationUser> users = await userDisplayQueries.LoadUsersAsync(userIds, cancellationToken);
        Dictionary<Guid, StudentDisplayInfo> students = await userDisplayQueries.LoadStudentDisplaysAsync(
            [diploma.StudentId],
            cancellationToken);
        students.TryGetValue(diploma.StudentId, out StudentDisplayInfo? studentDisplay);
        users.TryGetValue(diploma.StudentId, out ApplicationUser? student);

        string? supervisorName = diploma.SupervisorId is { } assignedSupervisorId
                                  && users.TryGetValue(assignedSupervisorId, out ApplicationUser? supervisor)
            ? supervisor.FullName
            : null;

        List<DiplomaComment> comments = await diplomaCommentQueries.ListForDiplomaReadAsync(
            diploma.Id,
            cancellationToken);
        Dictionary<Guid, string> authorNames = await userDisplayQueries.LoadFullNamesAsync(
            comments.Select(comment => comment.AuthorId).ToHashSet(),
            cancellationToken);
        DiplomaDocumentsBundleDto documents = await diplomaDocumentService.GetDocumentsAsync(
            diploma.Id,
            cancellationToken);

        MyDiplomaAssignmentsDto assignments = new(
            supervisorName,
            diploma.SupervisorId,
            diploma.SupervisorAssignmentStatus,
            diploma.TopicVersions.OrderByDescending(version => version.VersionNumber).FirstOrDefault()?.Title,
            diploma.TopicVersions.OrderByDescending(version => version.VersionNumber).FirstOrDefault()?.Status);

        MyDiplomaHistoryDto history = new(
            [],
            diploma.TopicVersions
                .OrderBy(version => version.VersionNumber)
                .Select(version => new StudentTopicVersionDto(
                    version.Id,
                    version.VersionNumber,
                    version.Title,
                    version.Status,
                    version.RejectionReason,
                    version.SubmittedAt,
                    version.ReviewedAt,
                    version.ReviewedById is { } reviewedById && users.TryGetValue(reviewedById, out ApplicationUser? reviewer)
                        ? reviewer.FullName
                        : null,
                    version.SupervisorReviewedAt,
                    version.SupervisorReviewedById is { } supervisorReviewedById
                    && users.TryGetValue(supervisorReviewedById, out ApplicationUser? supervisorReviewer)
                        ? supervisorReviewer.FullName
                        : null))
                .ToList(),
            comments
                .Select(comment => new DiplomaCommentDto(
                    authorNames.GetValueOrDefault(comment.AuthorId, "—"),
                    comment.Body,
                    comment.CreatedAt))
                .ToList(),
            diploma.AdmissionStepAttempts
                .OrderBy(attempt => attempt.RecordedAt)
                .Select(attempt => new StudentAdmissionAttemptDto(
                    attempt.Id,
                    attempt.Step,
                    attempt.AttemptNumber,
                    attempt.Outcome,
                    attempt.Comment,
                    users.TryGetValue(attempt.RecordedById, out ApplicationUser? recordedBy)
                        ? recordedBy.FullName
                        : "—",
                    attempt.RecordedAt,
                    attempt.IsSecretaryOverride))
                .ToList());

        IReadOnlyList<StudentTimelineEventDto> timeline = StudentTimelineBuilder.WithDefenceDate(
            StudentTimelineBuilder.Build(assignments, history, documents),
            diploma.DefenceDatePreference?.DefenceDateOption.Date,
            diploma.DefenceDatePreference?.RequestedAt,
            diploma.DefenceDate);

        ApplicationUser? reviewer = diploma.ReviewerId is { } assignedReviewerId
                                    && users.TryGetValue(assignedReviewerId, out ApplicationUser? assignedReviewer)
            ? assignedReviewer
            : null;
        DiplomaTopicVersion? approvedTopic = diploma.TopicVersions
            .Where(version => version.Status == TopicVersionStatus.Approved)
            .OrderByDescending(version => version.VersionNumber)
            .FirstOrDefault();
        string? supervisorApproverName = approvedTopic?.SupervisorReviewedById is { } supervisorApproverId
                                         && users.TryGetValue(supervisorApproverId, out ApplicationUser? supervisorApprover)
            ? supervisorApprover.FullName
            : supervisorName;
        string? headApproverName = approvedTopic?.ReviewedById is { } headApproverId
                                   && users.TryGetValue(headApproverId, out ApplicationUser? headApprover)
            ? headApprover.FullName
            : null;
        TopicApprovalDisplay? topicApproval = approvedTopic is not null
            ? TopicVersionApprovalFormatter.BuildApprovedDisplay(
                approvedTopic,
                supervisorApproverName,
                headApproverName)
            : null;
        StudentWorkflowProgressDto workflowProgress = StudentWorkflowProgressBuilder.Build(
            diploma,
            diploma.DefenceSession.Status == DefenceSessionStatus.Active,
            WorkflowAudience.Secretary,
            completedByNames: users.ToDictionary(user => user.Key, user => user.Value.FullName),
            people: new WorkflowPersonLabels(supervisorName, reviewer?.FullName, topicApproval));

        return new DepartmentDiplomaTimelineDto(
            diploma.Id,
            diploma.DefenceSessionId,
            studentDisplay?.FullName ?? student?.FullName ?? "—",
            student?.Email ?? "—",
            studentDisplay?.GroupName ?? "—",
            SecretarySessionLabel.Format(
                diploma.DefenceSession.Year,
                diploma.DefenceSession.Type,
                diploma.DefenceSession.Semester),
            timeline,
            workflowProgress)
        {
            Documents = documents,
            CanUploadSupervisorFeedback = diploma.DefenceSession.Status == DefenceSessionStatus.Active
                && diploma.LifecycleStatus != DiplomaLifecycleStatus.Admitted
                && diploma.SupervisorId == employeeId,
            CanUploadExternalReview = diploma.DefenceSession.Status == DefenceSessionStatus.Active
                && diploma.LifecycleStatus != DiplomaLifecycleStatus.Admitted
                && diploma.ReviewerId == employeeId,
        };
    }

    private async Task<bool> CanReadAsync(
        Guid userId,
        Diploma diploma,
        CancellationToken cancellationToken)
    {
        if (await departmentAuthorization.IsSuperAdminAsync(userId, cancellationToken))
        {
            return true;
        }

        if (await userDisplayQueries.IsActiveDepartmentEmployeeAsync(
                userId,
                diploma.DefenceSession.DepartmentId,
                cancellationToken))
        {
            return true;
        }

        IReadOnlyList<Guid> adminDepartmentIds = await departmentAuthorization.GetAdminDepartmentIdsAsync(
            userId,
            cancellationToken);
        if (adminDepartmentIds.Contains(diploma.DefenceSession.DepartmentId))
        {
            return true;
        }

        return await secretaryAccessService.CanAccessSessionAsync(
            userId,
            diploma.DefenceSessionId,
            cancellationToken);
    }
}
