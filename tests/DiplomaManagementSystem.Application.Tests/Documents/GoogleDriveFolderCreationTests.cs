using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Storage;

using Google.Apis.Drive.v3;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class GoogleDriveFolderCreationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EnsureFolder_SharedDrive_UsesRootAndHandlesQuota(bool quota)
    {
        using Handler handler = new(quota);
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions
            {
                GoogleDrive = new GoogleDriveOptions { RootFolderId = "root", SharedDriveId = "shared" },
            }), new Factory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);

        if (quota)
        {
            DomainException error = await Assert.ThrowsAsync<DomainException>(() => service.EnsureFolderAsync(null, "folder"));
            Assert.Contains("спільний диск", error.Message);
        }
        else
        {
            Assert.Equal("created", await service.EnsureFolderAsync(null, "folder"));
            Assert.True(handler.Created);
        }

        Assert.True(handler.Listed);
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

    private sealed class Handler(bool quota) : HttpMessageHandler
    {
        public bool Listed { get; private set; }
        public bool Created { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string json;
            System.Net.HttpStatusCode status = System.Net.HttpStatusCode.OK;
            if (request.Method == HttpMethod.Get)
            {
                Listed = true;
                Assert.Contains("shared", request.RequestUri!.Query);
                Assert.Contains("root", request.RequestUri.Query);
                status = quota ? System.Net.HttpStatusCode.Forbidden : status;
                json = quota ? "{\"error\":{\"code\":403,\"message\":\"storage quota exceeded\"}}" : "{\"files\":[]}";
            }
            else
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                Created = true;
                _ = await request.Content!.ReadAsStringAsync(cancellationToken);
                json = "{\"id\":\"created\"}";
            }

            return new HttpResponseMessage(status)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            };
        }
    }
}
