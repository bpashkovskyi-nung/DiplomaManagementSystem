using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Infrastructure.Storage;

using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace DiplomaManagementSystem.Application.Tests.Storage;

public sealed class LocalStorageLifecycleTests
{
    [Fact]
    public async Task Upload_WhenNameExists_PreservesOriginalAndChoosesNextAvailableName()
    {
        string root = Directory.CreateTempSubdirectory("local-storage-").FullName;
        try
        {
            LocalFileStorageService storage = Create(root);
            string folder = await storage.EnsureFolderAsync(null, "student");
            using MemoryStream first = new([1, 2, 3]);
            using MemoryStream second = new([4, 5]);
            StoredFileResult original = await storage.UploadFileAsync(folder, "work.pdf", new(first, "work.pdf", "application/pdf", 3));
            StoredFileResult duplicate = await storage.UploadFileAsync(folder, "work.pdf", new(second, "work.pdf", "application/pdf", 2));

            Assert.Equal("work.pdf", original.FileName);
            Assert.Equal("work_2.pdf", duplicate.FileName);
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(root, "files", "student", original.FileName)));
            Assert.Equal(new byte[] { 4, 5 }, File.ReadAllBytes(Path.Combine(root, "files", "student", duplicate.FileName)));
            await using (Stream read = await storage.OpenReadAsync(duplicate.FileId))
            {
                Assert.Equal(4, read.ReadByte());
            }
            await storage.DeleteFileAsync(duplicate.FileId);
            await Assert.ThrowsAsync<FileNotFoundException>(() => storage.OpenReadAsync(duplicate.FileId));
            Assert.True(await storage.FolderExistsAsync(folder));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task EnsureFolder_WithParent_CreatesNestedFolder()
    {
        string root = Directory.CreateTempSubdirectory("local-storage-").FullName;
        try
        {
            LocalFileStorageService storage = Create(root);
            string parent = await storage.EnsureFolderAsync(null, "parent");
            string child = await storage.EnsureFolderAsync(parent, "child");

            Assert.True(await storage.FolderExistsAsync(child));
            Assert.True(Directory.Exists(Path.Combine(root, "files", "parent", "child")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task OpenReadAsync_OutsideRoot_RejectsEncodedPath()
    {
        string root = Directory.CreateTempSubdirectory("local-storage-").FullName;
        try
        {
            LocalFileStorageService storage = Create(root);
            string folder = await storage.EnsureFolderAsync(null, "student");
            using MemoryStream content = new([1, 2, 3]);
            StoredFileResult file = await storage.UploadFileAsync(folder, "work.pdf", new(content, "work.pdf", "application/pdf", 3));
            await using Stream stream = await storage.OpenReadAsync(file.FileId);
            Assert.Equal(1, stream.ReadByte());

            string outside = Path.Combine(root, "outside.pdf");
            await File.WriteAllBytesAsync(outside, [4, 5, 6]);
            string encoded = LocalFilePathCodec.EncodePath(outside);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => storage.OpenReadAsync(encoded));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
    private static LocalFileStorageService Create(string root) => new(
        Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { Local = new() { RootPath = "files" } }),
        new TestEnvironment { ContentRootPath = root });

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
