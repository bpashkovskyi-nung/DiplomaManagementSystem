using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class DocumentReadFailureTests
{
    [Theory]
    [InlineData("report.pdf", "application/pdf", 0)]
    [InlineData("report.exe", "application/octet-stream", 1)]
    [InlineData("report.pdf", "application/pdf", 11)]
    public async Task UploadStudentWorkAsync_InvalidFile_RejectsBeforeAccessingDependencies(
        string name, string mime, long length)
    {
        DiplomaDocumentService service = new(null!, null!, null!, null!, null!, null!, null!, null!, null!,
            Microsoft.Extensions.Options.Options.Create(new DiplomaManagementSystem.Application.Options.FileStorageOptions
            {
                MaxFileSizeBytes = 10,
                AllowedExtensions = [".pdf"],
            }), null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        using MemoryStream stream = new();
        UploadFileContent file = new(stream, name, mime, length);

        await Assert.ThrowsAsync<DomainException>(() => service.UploadStudentWorkAsync(Guid.NewGuid(), Guid.NewGuid(), file));
    }

    [Fact]
    public async Task GetDocumentsAsync_StorageUnavailable_PropagatesFailureAndCancellationToken()
    {
        Guid diplomaId = Guid.NewGuid();
        using CancellationTokenSource cancellation = new();
        IOException failure = new("Storage unavailable");
        IDiplomaDocumentQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaDocumentQueries.ListForDiplomaReadAsync), method.Name);
            Assert.Equal(diplomaId, args[0]);
            Assert.Equal(cancellation.Token, args[1]);
            return Task.FromResult(new List<DiplomaDocument>
            {
                new() { DiplomaId = diplomaId, Kind = DiplomaDocumentKind.StudentWork, StorageFileId = "file-1" },
            });
        });
        IFileStorageService storage = WorkflowBoundaryTests.Stub.Make<IFileStorageService>((method, args) =>
        {
            Assert.Equal(nameof(IFileStorageService.GetViewUrlAsync), method.Name);
            Assert.Equal("file-1", args[0]);
            Assert.Equal(cancellation.Token, args[1]);
            return Task.FromException<string>(failure);
        });
        DiplomaDocumentService service = new(null!, null!, queries, null!, null!, null!, null!, null!, storage, null!, null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => service.GetDocumentsAsync(diplomaId, cancellation.Token)));
    }
}
