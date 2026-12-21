namespace DiplomaManagementSystem.Application.Documents.Contracts;

public sealed record DownloadedDiplomaDocument(Stream Content, string FileName, string MimeType);

public interface IDiplomaDocumentDownloadService
{
    Task<DownloadedDiplomaDocument?> OpenAsync(Guid userId, Guid documentId, CancellationToken cancellationToken = default);
}
