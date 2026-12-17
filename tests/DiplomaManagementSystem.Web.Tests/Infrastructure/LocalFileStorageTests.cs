using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Infrastructure.Storage;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Infrastructure;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("local-storage-test").FullName;

    private IFileStorageService CreateStorage()
    {
        Type type = typeof(DiplomaManagementSystem.Infrastructure.DependencyInjection).Assembly
            .GetType("DiplomaManagementSystem.Infrastructure.Storage.LocalFileStorageService", true)!;
        using ServiceProvider services = new ServiceCollection()
            .AddSingleton<IOptions<FileStorageOptions>>(Options.Create(new FileStorageOptions
            {
                Local = new LocalFileStorageOptions { RootPath = "files" }
            }))
            .AddSingleton<IHostEnvironment>(new TestHostEnvironment { ContentRootPath = root })
            .BuildServiceProvider();
        return (IFileStorageService)ActivatorUtilities.CreateInstance(services, type);
    }

    [Fact]
    public async Task UploadFileAsync_DuplicateName_PreservesBothFilesAndReturnsDistinctIds()
    {
        IFileStorageService storage = CreateStorage();
        string folder = await storage.EnsureFolderAsync(null, "student");
        using MemoryStream first = new([1, 2]);
        using MemoryStream second = new([3, 4, 5]);
        StoredFileResult original = await storage.UploadFileAsync(folder, "report.pdf",
            new UploadFileContent(first, "report.pdf", "application/pdf", 2));
        StoredFileResult duplicate = await storage.UploadFileAsync(folder, "report.pdf",
            new UploadFileContent(second, "report.pdf", "application/pdf", 3));

        Assert.Equal("report.pdf", original.FileName);
        Assert.Equal("report_2.pdf", duplicate.FileName);
        Assert.NotEqual(original.FileId, duplicate.FileId);
        Assert.Equal(3, duplicate.SizeBytes);
        Assert.Equal("application/pdf", duplicate.MimeType);
        Assert.Equal(new byte[] { 1, 2 }, await File.ReadAllBytesAsync(LocalFilePathCodec.DecodePath(original.FileId)));
        Assert.Equal(new byte[] { 3, 4, 5 }, await File.ReadAllBytesAsync(LocalFilePathCodec.DecodePath(duplicate.FileId)));
        Assert.Equal("/local-files/" + Uri.EscapeDataString(duplicate.FileId), await storage.GetViewUrlAsync(duplicate.FileId));
    }

    [Fact]
    public async Task EnsureFolderAsync_ChildAndDeletedFolder_ReportsExistence()
    {
        IFileStorageService storage = CreateStorage();
        string parent = await storage.EnsureFolderAsync(null, "parent");
        string child = await storage.EnsureFolderAsync(parent, "child");
        Assert.True(await storage.FolderExistsAsync(parent));
        Assert.True(await storage.FolderExistsAsync(child));
        Assert.Equal(Path.Combine(root, "files", "parent", "child"), LocalFilePathCodec.DecodePath(child));
        Directory.Delete(LocalFilePathCodec.DecodePath(child));
        Assert.False(await storage.FolderExistsAsync(child));
    }

    [Fact]
    public async Task DeleteFileAsync_Cancelled_PreservesFile()
    {
        IFileStorageService storage = CreateStorage();
        string folder = await storage.EnsureFolderAsync(null, "student");
        using MemoryStream content = new([7]);
        StoredFileResult file = await storage.UploadFileAsync(folder, "report.pdf",
            new UploadFileContent(content, "report.pdf", "application/pdf", 1));
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => storage.DeleteFileAsync(file.FileId, cancellation.Token));
        Assert.True(File.Exists(LocalFilePathCodec.DecodePath(file.FileId)));
        await storage.DeleteFileAsync(file.FileId);
        await Assert.ThrowsAsync<FileNotFoundException>(() => storage.GetViewUrlAsync(file.FileId));
    }

    public void Dispose() => Directory.Delete(root, true);

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
