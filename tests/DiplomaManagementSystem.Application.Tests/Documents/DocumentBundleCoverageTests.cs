using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Persistence.Contracts;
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
        DiplomaDocumentService service = new(null!, null!, queries, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);

        var bundle = await service.GetDocumentsAsync(diploma);
        Assert.Equal(2, bundle.StudentWorkVersions.Count);
        for (int i = 0; i < 2; i++)
        {
            Assert.Equal($"/diploma-documents/{documents[i].Id}/download", bundle.StudentWorkVersions[i].ViewUrl);
        }
        Assert.Equal($"/diploma-documents/{documents[2].Id}/download", bundle.LatestSupervisorFeedback?.ViewUrl);
        Assert.Equal($"/diploma-documents/{documents[3].Id}/download", bundle.LatestExternalReview?.ViewUrl);
        Assert.Equal($"/diploma-documents/{documents[4].Id}/download", bundle.LatestAntiPlagiarismReport?.ViewUrl);
        Assert.Equal(attempt, bundle.LatestSupervisorFeedback?.AdmissionStepAttemptId);
        Assert.NotNull(bundle.LatestExternalReview);
        Assert.NotNull(bundle.LatestAntiPlagiarismReport);
    }
}
