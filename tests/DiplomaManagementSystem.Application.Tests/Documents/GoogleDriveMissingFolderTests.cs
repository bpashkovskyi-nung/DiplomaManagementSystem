using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Infrastructure.Storage;

using Google.Apis.Drive.v3;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class GoogleDriveMissingFolderTests
{
    [Fact]
    public async Task FolderExistsAsync_NotFound_ReturnsFalse()
    {
        using Handler handler = new();
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            new Factory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);

        Assert.False(await service.FolderExistsAsync("missing"));
        Assert.True(handler.Called);
    }

    private sealed class Factory(Handler handler) : IGoogleDriveServiceFactory
    {
        public DriveService Create() => new(new Google.Apis.Services.BaseClientService.Initializer
        {
            HttpClientFactory = new HttpFactory(handler),
            ApplicationName = "test",
        });
    }

    private sealed class HttpFactory(Handler handler) : Google.Apis.Http.HttpClientFactory
    {
        protected override HttpMessageHandler CreateHandler(Google.Apis.Http.CreateHttpClientArgs args) => handler;
    }

    private sealed class Handler : HttpMessageHandler
    {
        public bool Called { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Called = true;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound)
            {
                Content = new StringContent("{\"error\":{\"code\":404,\"message\":\"missing\"}}",
                    System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }
}
