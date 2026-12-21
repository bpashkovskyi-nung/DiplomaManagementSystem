using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Storage;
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

}
