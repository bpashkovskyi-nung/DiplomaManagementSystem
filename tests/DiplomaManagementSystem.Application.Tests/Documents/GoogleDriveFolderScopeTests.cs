using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Infrastructure.Storage;

using Google.Apis.Drive.v3;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class GoogleDriveFolderScopeTests
{
    [Theory]
    [InlineData("{\"id\":\"folder\",\"mimeType\":\"application/vnd.google-apps.folder\"}", true)]
    [InlineData("{\"id\":\"folder\",\"mimeType\":\"application/vnd.google-apps.folder\",\"trashed\":true}", false)]
    [InlineData("{\"id\":\"folder\",\"mimeType\":\"application/pdf\"}", false)]
    public async Task FolderExistsAsync_Metadata_ValidatesFolderTypeAndTrash(string metadata, bool expected)
    {
        using Handler handler = new(metadata);
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            new Factory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);

        Assert.Equal(expected, await service.FolderExistsAsync("folder"));
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task FolderExistsAsync_EmptyId_DoesNotCallDrive()
    {
        using Handler handler = new("{}");
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            new Factory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);

        Assert.False(await service.FolderExistsAsync(" "));
        Assert.Equal(0, handler.RequestCount);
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

    private sealed class Handler(string metadata) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequestCount++;
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Contains("/files/folder", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(metadata, System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }
}
