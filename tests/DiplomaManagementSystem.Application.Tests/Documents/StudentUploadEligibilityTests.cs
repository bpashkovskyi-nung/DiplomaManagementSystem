using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class StudentUploadEligibilityTests
{
    [Theory]
    [InlineData(DiplomaLifecycleStatus.DocumentsInProgress, false, false, "Topic must be approved")]
    [InlineData(DiplomaLifecycleStatus.Admitted, true, true, "Work cannot be uploaded after admission")]
    [InlineData(DiplomaLifecycleStatus.TopicApproved, true, false, "Рецензента ще не призначено")]
    [InlineData(DiplomaLifecycleStatus.SupervisorConfirmed, true, true, "Work upload is not available")]
    public async Task UploadStudentWorkAsync_IneligibleState_RejectsBeforeStorage(
        DiplomaLifecycleStatus status, bool approvedTopic, bool reviewerAssigned, string expected)
    {
        Guid studentId = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            LifecycleStatus = status,
            ReviewerId = reviewerAssigned ? Guid.NewGuid() : null,
            ReviewAssignmentStatus = reviewerAssigned ? ReviewAssignmentStatus.Assigned : default,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
            TopicVersions = [new DiplomaTopicVersion { Status = approvedTopic ? TopicVersionStatus.Approved : TopicVersionStatus.Rejected }]
        };
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, args) =>
        {
            Assert.Equal(new DiplomaWritableCriteria(diploma.Id, StudentId: studentId, IncludeTopicVersions: true), args[0]);
            return Task.FromResult<Diploma?>(diploma);
        });
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        DiplomaDocumentService service = new(null!, queries, null!, null!, null!, guard, null!, null!, null!,
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { AllowedExtensions = [".pdf"] }),
            null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        using MemoryStream stream = new([1]);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() => service.UploadStudentWorkAsync(
            studentId, diploma.Id, new UploadFileContent(stream, "work.pdf", "application/pdf", 1)));

        Assert.Contains(expected, error.Message);
        Assert.Empty(diploma.Documents);
        Assert.Null(diploma.StorageFolderId);
    }
}
