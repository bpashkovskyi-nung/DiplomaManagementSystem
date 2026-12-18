using DiplomaManagementSystem.Application.Options;

using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Infrastructure.Storage;

internal interface IGoogleDriveServiceFactory
{
    DriveService Create();
}

internal sealed class GoogleDriveServiceFactory(IOptions<FileStorageOptions> options, IHostEnvironment hostEnvironment) : IGoogleDriveServiceFactory
{
    public DriveService Create()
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

}
