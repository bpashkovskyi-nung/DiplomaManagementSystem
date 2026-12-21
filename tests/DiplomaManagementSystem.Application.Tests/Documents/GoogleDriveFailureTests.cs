using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Infrastructure.Storage;

using Google.Apis.Drive.v3;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class GoogleDriveFailureTests
{
    [Fact]
    public async Task DeleteFileAsync_FactoryFails_PropagatesOriginalFailure()
    {
        IOException failure = new("unavailable");
        FailingFactory factory = new(failure);
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            factory, NullLogger<GoogleDriveFileStorageService>.Instance);

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => service.DeleteFileAsync("file")));
        Assert.Equal(1, factory.Calls);
    }

    [Fact]
    public async Task OpenReadAsync_Cancellation_PropagatesWithoutWrapping()
    {
        OperationCanceledException cancellation = new();
        FailingFactory factory = new(cancellation);
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            factory, NullLogger<GoogleDriveFileStorageService>.Instance);

        Assert.Same(cancellation, await Assert.ThrowsAsync<OperationCanceledException>(() => service.OpenReadAsync("file")));
    }

    private sealed class FailingFactory(Exception error) : IGoogleDriveServiceFactory
    {
        public int Calls { get; private set; }

        public DriveService Create()
        {
            Calls++;
            throw error;
        }
    }
}
