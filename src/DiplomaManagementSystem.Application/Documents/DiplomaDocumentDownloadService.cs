using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Documents;

internal sealed class DiplomaDocumentDownloadService(
    IApplicationDbContext dbContext,
    IDepartmentAuthorizationService departmentAuthorization,
    IAnnualRoleQueries annualRoleQueries,
    IFileStorageService storage) : IDiplomaDocumentDownloadService
{
    public async Task<DownloadedDiplomaDocument?> OpenAsync(
        Guid userId,
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        DiplomaDocument? document = await dbContext.DiplomaDocuments
            .AsNoTracking()
            .Include(item => item.Diploma)
            .ThenInclude(diploma => diploma.DefenceSession)
            .SingleOrDefaultAsync(item => item.Id == documentId, cancellationToken);

        if (document is null || !await CanDownloadAsync(document.Diploma, userId, cancellationToken))
        {
            return null;
        }

        Stream content = await storage.OpenReadAsync(document.StorageFileId, cancellationToken);
        return new DownloadedDiplomaDocument(content, document.FileName, document.MimeType);
    }

    private async Task<bool> CanDownloadAsync(Diploma diploma, Guid userId, CancellationToken cancellationToken)
    {
        if (await departmentAuthorization.IsSuperAdminAsync(userId, cancellationToken))
        {
            return true;
        }

        Guid departmentId = diploma.DefenceSession.DepartmentId;
        if (departmentId == Guid.Empty)
        {
            return false;
        }

        IReadOnlyList<Guid> adminDepartments = await departmentAuthorization.GetAdminDepartmentIdsAsync(
            userId, cancellationToken);
        if (adminDepartments.Contains(departmentId))
        {
            return true;
        }

        if (diploma.DefenceSession.Status != DefenceSessionStatus.Active)
        {
            return false;
        }

        IReadOnlyList<Guid> employeeDepartments = await departmentAuthorization.GetEmployeeDepartmentIdsAsync(
            userId, cancellationToken);
        if (!employeeDepartments.Contains(departmentId))
        {
            return false;
        }

        if (await annualRoleQueries.CanAccessSessionAsSecretaryAsync(userId, diploma.DefenceSessionId, cancellationToken))
        {
            return true;
        }

        int currentIndex = diploma.CurrentAdmissionStep is AdmissionStep step
            ? AdmissionStepSequence.WorkflowOrder.ToList().IndexOf(step)
            : diploma.LifecycleStatus is DiplomaLifecycleStatus.Admitted or DiplomaLifecycleStatus.ReadyForAdmission
                ? AdmissionStepSequence.WorkflowOrder.Count
                : -1;

        int supervisorIndex = AdmissionStepSequence.WorkflowOrder.ToList().IndexOf(AdmissionStep.SupervisorFeedback);
        int reviewerIndex = AdmissionStepSequence.WorkflowOrder.ToList().IndexOf(AdmissionStep.ExternalReview);
        return diploma.SupervisorId == userId
                   && diploma.SupervisorAssignmentStatus == SupervisorAssignmentStatus.Confirmed
                   && currentIndex >= supervisorIndex
               || diploma.ReviewerId == userId
                   && diploma.ReviewAssignmentStatus is ReviewAssignmentStatus.Assigned or ReviewAssignmentStatus.Completed
                   && currentIndex >= reviewerIndex
               || currentIndex >= AdmissionStepSequence.WorkflowOrder.ToList().IndexOf(AdmissionStep.FormattingReview)
                   && await annualRoleQueries.HasRoleForSessionAsync(
                       userId, diploma.DefenceSessionId, AnnualRoleType.FormattingReviewer, cancellationToken)
               || currentIndex >= AdmissionStepSequence.WorkflowOrder.ToList().IndexOf(AdmissionStep.AntiPlagiarismClearance)
                   && await annualRoleQueries.HasRoleForSessionAsync(
                       userId, diploma.DefenceSessionId, AnnualRoleType.AntiPlagiarismOfficer, cancellationToken);
    }
}
