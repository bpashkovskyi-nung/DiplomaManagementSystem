using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Domain.Exceptions;


namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class DiplomaDocumentServiceValidationTests
{
    private readonly DiplomaDocumentService service = new(
        null!, null!, null!, null!, null!, null!, null!, null!, null!,
        Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { MaxFileSizeBytes = 100, AllowedExtensions = [".pdf"] }),
        null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);

    [Theory]
    [InlineData(0, "Файл порожній.")]
    [InlineData(-1, "Файл порожній.")]
    [InlineData(101, "Файл перевищує максимально дозволений розмір.")]
    public void ValidateUploadFile_InvalidLength_Rejects(long length, string message)
    {
        UploadFileContent file = new(Stream.Null, "work.pdf", "application/pdf", length);

        DomainException error = Assert.Throws<DomainException>(() => service.ValidateUploadFile(file));

        Assert.Equal(message, error.Message);
    }

    [Theory]
    [InlineData("work.exe", "application/octet-stream")]
    [InlineData("work.pdf", "image/png")]
    [InlineData("work.docx", "application/octet-stream")]
    public void ValidateUploadFile_UnsupportedOrDisallowedFormat_Rejects(string name, string mime)
    {
        UploadFileContent file = new(Stream.Null, name, mime, 1);

        Assert.Throws<DomainException>(() => service.ValidateUploadFile(file));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public void ValidateUploadFile_AllowedPdfWithinLimits_Accepts(long length)
    {
        UploadFileContent file = new(Stream.Null, "work.PDF", "application/octet-stream", length);

        service.ValidateUploadFile(file);
    }
}
