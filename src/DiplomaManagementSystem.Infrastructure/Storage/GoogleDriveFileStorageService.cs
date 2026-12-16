using System.Net;

using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Domain.Exceptions;

using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Google.Apis.Upload;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using DriveFile = Google.Apis.Drive.v3.Data.File;

namespace DiplomaManagementSystem.Infrastructure.Storage;

internal sealed class GoogleDriveFileStorageService(
    IOptions<FileStorageOptions> options,
    IHostEnvironment hostEnvironment,
    ILogger<GoogleDriveFileStorageService> logger) : IFileStorageService
{
    private const string FolderMimeType = "application/vnd.google-apps.folder";
    private string? _requiredDriveId;

    public Task<string> EnsureFolderAsync(
        string? parentFolderId,
        string folderName,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            () => EnsureFolderCoreAsync(parentFolderId, folderName, cancellationToken),
            "folder creation",
            "Не вдалося підготувати теку для файлу роботи. Зверніться до адміністратора.");
    }

    public Task<StoredFileResult> UploadFileAsync(
        string parentFolderId,
        string fileName,
        UploadFileContent content,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            () => UploadFileCoreAsync(parentFolderId, fileName, content, cancellationToken),
            "file upload",
            "Не вдалося зберегти файл у сховищі. Спробуйте ще раз.");
    }

    public async Task DeleteFileAsync(string fileId, CancellationToken cancellationToken = default)
    {
        DriveService service = CreateDriveService();
        await service.Files.Delete(fileId).ExecuteAsync(cancellationToken);
    }

    public Task<string> GetViewUrlAsync(string fileId, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            () => GetViewUrlCoreAsync(fileId, cancellationToken),
            "view link",
            "Не вдалося відкрити файл у сховищі. Спробуйте ще раз.");
    }

    public async Task<bool> FolderExistsAsync(string folderId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folderId))
        {
            return false;
        }

        try
        {
            DriveService service = CreateDriveService();
            string? requiredDriveId = await GetRequiredDriveIdAsync(service, cancellationToken);
            DriveFile? folder = await GetFileMetadataAsync(service, folderId, "id,trashed,mimeType,driveId", cancellationToken);
            if (folder is null || folder.Trashed == true || folder.MimeType != FolderMimeType)
            {
                return false;
            }

            return requiredDriveId is null
                   || string.Equals(folder.DriveId, requiredDriveId, StringComparison.Ordinal);
        }
        catch (GoogleApiException exception) when (exception.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    private async Task<string> EnsureFolderCoreAsync(
        string? parentFolderId,
        string folderName,
        CancellationToken cancellationToken)
    {
        GoogleDriveOptions driveOptions = options.Value.GoogleDrive;
        DriveService service = CreateDriveService();
        string parent = GoogleDriveLocation.ResolveParentFolderId(parentFolderId, driveOptions.RootFolderId);

        string? existingFolderId = await FindChildFolderIdAsync(service, parent, folderName, cancellationToken);
        if (existingFolderId is not null)
        {
            return existingFolderId;
        }

        DriveFile folderMetadata = new()
        {
            Name = folderName,
            MimeType = FolderMimeType,
            Parents = [parent],
        };

        FilesResource.CreateRequest request = service.Files.Create(folderMetadata);
        request.SupportsAllDrives = true;
        request.Fields = "id";
        DriveFile created = await request.ExecuteAsync(cancellationToken);
        return created.Id;
    }

    private async Task<StoredFileResult> UploadFileCoreAsync(
        string parentFolderId,
        string fileName,
        UploadFileContent content,
        CancellationToken cancellationToken)
    {
        DriveService service = CreateDriveService();

        DriveFile fileMetadata = new()
        {
            Name = fileName,
            Parents = [parentFolderId],
        };

        (Stream body, bool ownsBody) = await OpenSeekableBodyAsync(content.Content, cancellationToken);
        try
        {
            string contentType = string.IsNullOrWhiteSpace(content.ContentType)
                ? "application/octet-stream"
                : content.ContentType;
            FilesResource.CreateMediaUpload uploadRequest = service.Files.Create(fileMetadata, body, contentType);
            uploadRequest.SupportsAllDrives = true;
            uploadRequest.Fields = "id,name,mimeType,size";
            IUploadProgress progress = await uploadRequest.UploadAsync(cancellationToken);
            if (progress.Status != UploadStatus.Completed || uploadRequest.ResponseBody is null)
            {
                if (progress.Exception is not null)
                {
                    logger.LogError(progress.Exception, "Google Drive upload failed for {FileName}.", fileName);
                }

                throw new DomainException("Не вдалося зберегти файл у сховищі. Спробуйте ще раз.");
            }

            DriveFile uploaded = uploadRequest.ResponseBody;
            return new StoredFileResult(
                uploaded.Id,
                uploaded.Name,
                uploaded.MimeType ?? contentType,
                uploaded.Size ?? content.Length);
        }
        finally
        {
            if (ownsBody)
            {
                await body.DisposeAsync();
            }
        }
    }

    private async Task<string> GetViewUrlCoreAsync(string fileId, CancellationToken cancellationToken)
    {
        try
        {
            DriveService service = CreateDriveService();
            FilesResource.GetRequest request = service.Files.Get(fileId);
            request.SupportsAllDrives = true;
            request.Fields = "webViewLink";
            DriveFile file = await request.ExecuteAsync(cancellationToken);
            return file.WebViewLink ?? BuildFallbackViewUrl(fileId);
        }
        catch (GoogleApiException exception) when (exception.HttpStatusCode == HttpStatusCode.NotFound)
        {
            logger.LogWarning(exception, "Google Drive file {FileId} was not found.", fileId);
            return BuildFallbackViewUrl(fileId);
        }
    }

    private static string BuildFallbackViewUrl(string fileId) =>
        $"https://drive.google.com/file/d/{fileId}/view";

    private DriveService CreateDriveService()
    {
        GoogleDriveOptions driveOptions = options.Value.GoogleDrive;
        string serviceAccountPath = GoogleDriveLocation.ResolveServiceAccountPath(
            hostEnvironment.ContentRootPath,
            driveOptions.ServiceAccountJsonPath);

        GoogleCredential credential;
        using (FileStream stream = new(serviceAccountPath, FileMode.Open, FileAccess.Read))
        {
            credential = GoogleCredential.FromStream(stream)
                .CreateScoped(DriveService.Scope.Drive);
        }

        if (!string.IsNullOrWhiteSpace(driveOptions.ImpersonateUserEmail))
        {
            credential = credential.CreateWithUser(driveOptions.ImpersonateUserEmail);
        }

        return new DriveService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Diploma Management System",
        });
    }

    private async Task<string?> FindChildFolderIdAsync(
        DriveService service,
        string parentFolderId,
        string folderName,
        CancellationToken cancellationToken)
    {
        string escapedName = folderName.Replace("'", "\\'", StringComparison.Ordinal);
        FilesResource.ListRequest request = service.Files.List();
        request.SupportsAllDrives = true;
        request.IncludeItemsFromAllDrives = true;
        string? requiredDriveId = await GetRequiredDriveIdAsync(service, cancellationToken);
        if (!string.IsNullOrWhiteSpace(requiredDriveId))
        {
            request.Corpora = "drive";
            request.DriveId = requiredDriveId;
        }
        else
        {
            request.Corpora = "allDrives";
        }

        request.Q = $"mimeType='{FolderMimeType}' and name='{escapedName}' and '{parentFolderId}' in parents and trashed=false";
        request.Fields = "files(id,name)";
        Google.Apis.Drive.v3.Data.FileList response = await request.ExecuteAsync(cancellationToken);
        return response.Files?.FirstOrDefault()?.Id;
    }

    private async Task<string?> GetRequiredDriveIdAsync(DriveService service, CancellationToken cancellationToken)
    {
        if (_requiredDriveId is not null)
        {
            return _requiredDriveId;
        }

        GoogleDriveOptions driveOptions = options.Value.GoogleDrive;
        if (!string.IsNullOrWhiteSpace(driveOptions.SharedDriveId))
        {
            _requiredDriveId = driveOptions.SharedDriveId;
            return _requiredDriveId;
        }

        if (!string.IsNullOrWhiteSpace(driveOptions.RootFolderId))
        {
            DriveFile? rootFolder = await GetFileMetadataAsync(
                service,
                driveOptions.RootFolderId,
                "id,driveId",
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(rootFolder?.DriveId))
            {
                _requiredDriveId = rootFolder.DriveId;
                return _requiredDriveId;
            }
        }

        return null;
    }

    private static async Task<DriveFile?> GetFileMetadataAsync(
        DriveService service,
        string fileId,
        string fields,
        CancellationToken cancellationToken)
    {
        FilesResource.GetRequest request = service.Files.Get(fileId);
        request.SupportsAllDrives = true;
        request.Fields = fields;
        return await request.ExecuteAsync(cancellationToken);
    }

    private static async Task<(Stream Body, bool OwnsBody)> OpenSeekableBodyAsync(
        Stream content,
        CancellationToken cancellationToken)
    {
        if (content.CanSeek)
        {
            if (content.Position != 0)
            {
                content.Position = 0;
            }

            return (content, false);
        }

        MemoryStream buffer = new();
        await content.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        return (buffer, true);
    }

    private async Task<T> ExecuteAsync<T>(
        Func<Task<T>> action,
        string operation,
        string userMessage)
    {
        try
        {
            return await action();
        }
        catch (Exception exception) when (exception is not DomainException and not OperationCanceledException)
        {
            logger.LogError(exception, "Google Drive operation failed. {Operation}", operation);
            if (exception is GoogleApiException { HttpStatusCode: HttpStatusCode.Forbidden } googleException
                && googleException.Message.Contains("storage quota", StringComparison.OrdinalIgnoreCase))
            {
                throw new DomainException(
                    "Службовий акаунт не може зберігати файли в особистому Google Drive. "
                    + "Використовуйте спільний диск організації. Зверніться до адміністратора.");
            }

            throw new DomainException(userMessage);
        }
    }
}
