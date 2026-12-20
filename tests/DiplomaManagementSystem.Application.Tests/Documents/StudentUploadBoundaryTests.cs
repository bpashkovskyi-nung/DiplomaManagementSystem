using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class StudentUploadBoundaryTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void ValidateUploadFile_WithinSizeBoundary_AcceptsFile(int length)
    {
        DiplomaDocumentService service = new(null!, null!, null!, null!, null!, null!, null!, null!, null!,
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions
            {
                MaxFileSizeBytes = 10,
                AllowedExtensions = [".pdf"],
            }), null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);

        service.ValidateUploadFile(new UploadFileContent(Stream.Null, "work.pdf", "application/pdf", length));
    }

    [Fact]
    public async Task UploadStudentWorkAsync_OtherStudent_DoesNotAccessStorage()
    {
        Guid student = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindWritableAsync), method.Name);
            Assert.Equal(new DiplomaWritableCriteria(diploma, StudentId: student, IncludeTopicVersions: true), args[0]);
            return Task.FromResult<Diploma?>(null);
        });
        DiplomaDocumentService service = new(null!, queries, null!, null!, null!, null!, null!, null!, null!,
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions
            {
                MaxFileSizeBytes = 10,
                AllowedExtensions = [".pdf"],
            }), null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);

        await Assert.ThrowsAsync<DomainException>(() => service.UploadStudentWorkAsync(
            student, diploma, new UploadFileContent(Stream.Null, "work.pdf", "application/pdf", 1)));
    }
}
