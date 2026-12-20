using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class DocumentBulkProjectionTests
{
    [Fact]
    public async Task GetLatestStudentWorkByDiplomaIdsAsync_MissingDocuments_ReturnsOnlyAvailableLinks()
    {
        Guid first = Guid.NewGuid();
        Guid missing = Guid.NewGuid();
        Guid attempt = Guid.NewGuid();
        using CancellationTokenSource cancellation = new();
        IDiplomaDocumentQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaDocumentQueries.GetLatestStudentWorkByDiplomaIdsAsync), method.Name);
            Assert.Equal(cancellation.Token, args[1]);
            return Task.FromResult(new Dictionary<Guid, DiplomaDocument>
            {
                [first] = new()
                {
                    Id = Guid.NewGuid(),
                    Kind = DiplomaDocumentKind.StudentWork,
                    VersionNumber = 3,
                    StorageFileId = "work",
                    AdmissionStepAttemptId = attempt,
                },
            });
        });
        IFileStorageService storage = WorkflowBoundaryTests.Stub.Make<IFileStorageService>((method, args) =>
        {
            Assert.Equal(nameof(IFileStorageService.GetViewUrlAsync), method.Name);
            Assert.Equal("work", args[0]);
            Assert.Equal(cancellation.Token, args[1]);
            return Task.FromResult("/test/work");
        });
        DiplomaDocumentService service = new(null!, null!, queries, null!, null!, null!, null!, null!,
            storage, null!, null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);

        var result = await service.GetLatestStudentWorkByDiplomaIdsAsync([first, missing], cancellation.Token);

        var document = Assert.Single(result).Value;
        Assert.Equal(3, document.VersionNumber);
        Assert.Equal("/test/work", document.ViewUrl);
        Assert.Equal(attempt, document.AdmissionStepAttemptId);
        Assert.False(result.ContainsKey(missing));
    }
}
