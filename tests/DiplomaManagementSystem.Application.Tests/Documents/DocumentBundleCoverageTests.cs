using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class DocumentBundleCoverageTests
{
    [Fact]
    public async Task GetDocumentsAsync_MixedKinds_MapsVersionsAndAttemptLinks()
    {
        Guid diploma = Guid.NewGuid();
        Guid attempt = Guid.NewGuid();
        List<DiplomaDocument> documents =
        [
            new() { Id = Guid.NewGuid(), Kind = DiplomaDocumentKind.StudentWork, VersionNumber = 1, StorageFileId = "work1" },
            new() { Id = Guid.NewGuid(), Kind = DiplomaDocumentKind.StudentWork, VersionNumber = 2, StorageFileId = "work2" },
            new() { Id = Guid.NewGuid(), Kind = DiplomaDocumentKind.SupervisorFeedback, StorageFileId = "feedback", AdmissionStepAttemptId = attempt },
            new() { Id = Guid.NewGuid(), Kind = DiplomaDocumentKind.ExternalReview, StorageFileId = "review" },
            new() { Id = Guid.NewGuid(), Kind = DiplomaDocumentKind.AntiPlagiarismReport, StorageFileId = "report" },
        ];
        IDiplomaDocumentQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentQueries>((_, args) =>
        {
            Assert.Equal(diploma, args[0]);
            return Task.FromResult(documents);
        });
        IFileStorageService storage = WorkflowBoundaryTests.Stub.Make<IFileStorageService>((_, args) =>
            Task.FromResult("/files/" + args[0]));
        DiplomaDocumentService service = new(null!, null!, queries, null!, null!, null!, null!, null!,
            storage, null!, null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);

        var bundle = await service.GetDocumentsAsync(diploma);
        Assert.Equal(2, bundle.StudentWorkVersions.Count);
        Assert.Equal("/files/work2", bundle.StudentWorkVersions[1].ViewUrl);
        Assert.Equal(attempt, bundle.LatestSupervisorFeedback?.AdmissionStepAttemptId);
        Assert.NotNull(bundle.LatestExternalReview);
        Assert.NotNull(bundle.LatestAntiPlagiarismReport);
    }
}
