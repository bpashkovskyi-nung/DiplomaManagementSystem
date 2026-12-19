using System.Net;
using System.Text;

using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Storage;

using Google.Apis.Drive.v3;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class GoogleDriveUploadTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadFileAsync_NonSeekableContent_BuffersAndPreservesCallerStream(bool fail)
    {
        using UploadHandler handler = new(fail);
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            new Factory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);
        using NonSeekableStream stream = new([1, 2, 3]);
        UploadFileContent content = new(stream, "work.pdf", "application/pdf", 3);

        if (fail)
        {
            await Assert.ThrowsAsync<DomainException>(() => service.UploadFileAsync("parent", "work.pdf", content));
        }
        else
        {
            var result = await service.UploadFileAsync("parent", "work.pdf", content);
            Assert.Equal("uploaded", result.FileId);
            Assert.Equal(new byte[] { 1, 2, 3 }, handler.Bytes);
        }

        Assert.True(handler.Started);
        Assert.False(stream.Disposed);
    }

    [Fact]
    public async Task UploadFileAsync_CancelledBuffering_DoesNotSendOrDisposeCallerStream()
    {
        using UploadHandler handler = new(false);
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()),
            new Factory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);
        using CancellationTokenSource cancellation = new();
        using CancelledStream stream = new(cancellation);
        UploadFileContent content = new(stream, "work.pdf", "application/pdf", 3);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.UploadFileAsync("parent", "work.pdf", content, cancellation.Token));

        Assert.False(handler.Started);
        Assert.False(stream.Disposed);
    }

    [Fact]
    public async Task FolderExistsAsync_DifferentDrive_ReturnsFalse()
    {
        using UploadHandler handler = new(false);
        GoogleDriveFileStorageService service = new(
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions
            {
                GoogleDrive = new GoogleDriveOptions { SharedDriveId = "expected" },
            }),
            new Factory(handler), NullLogger<GoogleDriveFileStorageService>.Instance);

        Assert.False(await service.FolderExistsAsync("folder"));
        Assert.True(handler.MetadataRead);
    }
    private sealed class CancelledStream(CancellationTokenSource cancellation) : MemoryStream
    {
        public bool Disposed { get; private set; }
        public override bool CanSeek => false;
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            cancellation.Cancel();
            return Task.FromCanceled(cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public bool Disposed { get; private set; }
        public override bool CanSeek => false;
        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class Factory(UploadHandler handler) : IGoogleDriveServiceFactory
    {
        public DriveService Create() => new(new Google.Apis.Services.BaseClientService.Initializer
        {
            HttpClientFactory = new HttpFactory(handler),
            ApplicationName = "test",
        });
    }

    private sealed class HttpFactory(UploadHandler handler) : Google.Apis.Http.HttpClientFactory
    {
        protected override HttpMessageHandler CreateHandler(Google.Apis.Http.CreateHttpClientArgs args) => handler;
    }

    private sealed class UploadHandler(bool fail) : HttpMessageHandler
    {
        public bool MetadataRead { get; private set; }
        public bool Started { get; private set; }
        public byte[] Bytes { get; private set; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
            {
                Assert.Contains("/files/folder", request.RequestUri!.AbsolutePath);
                MetadataRead = true;
                return Json(HttpStatusCode.OK, """{"id":"folder","mimeType":"application/vnd.google-apps.folder","driveId":"other"}""");
            }

            if (request.Method == HttpMethod.Post)
            {
                Started = true;
                if (fail)
                {
                    return Json(HttpStatusCode.BadRequest, """{"error":{"code":400,"message":"bad request"}}""");
                }

                _ = await request.Content!.ReadAsStringAsync(cancellationToken);
                HttpResponseMessage response = new(HttpStatusCode.OK);
                response.Headers.Location = new Uri("https://example.invalid/upload");
                return response;
            }

            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.Equal("example.invalid", request.RequestUri!.Host);
            Bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            return Json(HttpStatusCode.OK, """{"id":"uploaded","name":"work.pdf","mimeType":"application/pdf","size":"3"}""");
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string json) => new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }
}
