using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Infrastructure.Storage;

using Google.Apis.Drive.v3;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class GoogleDriveHttpTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetViewUrlAsync_Response_ReturnsLinkOrFallback(bool missing)
    {
        using DriveHandler handler = new(missing ? System.Net.HttpStatusCode.NotFound : System.Net.HttpStatusCode.OK,
            "{\"webViewLink\":\"https://example.invalid/view\"}");
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            new FakeFactory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);

        string url = await service.GetViewUrlAsync("file123");

        Assert.Equal(missing ? "https://drive.google.com/file/d/file123/view" : "https://example.invalid/view", url);
        Assert.Single(handler.Requests);
        Assert.Contains("/files/file123", handler.Requests[0]);
    }

    [Fact]
    public async Task DeleteFileAsync_Success_SendsDelete()
    {
        using DriveHandler handler = new(System.Net.HttpStatusCode.NoContent, string.Empty);
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            new FakeFactory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);

        await service.DeleteFileAsync("file123");

        Assert.Single(handler.Requests);
        Assert.StartsWith("DELETE ", handler.Requests[0]);
    }

    [Fact]
    public async Task EnsureFolderAsync_ExistingFolder_ReusesWithoutCreating()
    {
        using DriveHandler handler = new(System.Net.HttpStatusCode.OK, "{\"files\":[{\"id\":\"existing\",\"name\":\"folder\"}]}");
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            new FakeFactory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);

        string folder = await service.EnsureFolderAsync("parent", "folder");

        Assert.Equal("existing", folder);
        Assert.Single(handler.Requests);
        Assert.StartsWith("GET ", handler.Requests[0]);
    }

    [Fact]
    public async Task EnsureFolderAsync_BadRequest_ConvertsToDomainFailure()
    {
        using DriveHandler handler = new(System.Net.HttpStatusCode.BadRequest, "{\"error\":{\"code\":400,\"message\":\"bad request\"}}");
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            new FakeFactory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);

        await Assert.ThrowsAsync<DiplomaManagementSystem.Domain.Exceptions.DomainException>(() =>
            service.EnsureFolderAsync("parent", "folder"));
        Assert.Single(handler.Requests);
    }
    [Fact]
    public async Task UploadFileAsync_BadRequest_ReturnsDomainFailure()
    {
        using DriveHandler handler = new(System.Net.HttpStatusCode.BadRequest, "{\"error\":{\"code\":400,\"message\":\"bad request\"}}");
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            new FakeFactory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);
        using MemoryStream content = new([1, 2, 3]);

        await Assert.ThrowsAsync<DiplomaManagementSystem.Domain.Exceptions.DomainException>(() =>
            service.UploadFileAsync("parent", "work.pdf", new DiplomaManagementSystem.Application.Storage.UploadFileContent(
                content, "work.pdf", "application/pdf", 3)));
        Assert.NotEmpty(handler.Requests);
    }
    private sealed class FakeFactory(DriveHandler handler) : IGoogleDriveServiceFactory
    {
        public DriveService Create() => new(new Google.Apis.Services.BaseClientService.Initializer
        {
            HttpClientFactory = new FakeHttpFactory(handler),
            ApplicationName = "test",
        });
    }

    private sealed class FakeHttpFactory(DriveHandler handler) : Google.Apis.Http.HttpClientFactory
    {
        protected override HttpMessageHandler CreateHandler(Google.Apis.Http.CreateHttpClientArgs args) => handler;
    }

    private sealed class DriveHandler(System.Net.HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add($"{request.Method} {request.RequestUri?.AbsolutePath}");
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }
}
