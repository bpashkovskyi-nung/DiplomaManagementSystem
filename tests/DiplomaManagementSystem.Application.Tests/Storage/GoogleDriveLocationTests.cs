using DiplomaManagementSystem.Infrastructure.Storage;

namespace DiplomaManagementSystem.Application.Tests.Storage;

public sealed class GoogleDriveLocationTests
{
    [Fact]
    public void ResolveServiceAccountPath_WhenConfiguredPathIsRootRelative_UsesContentRoot()
    {
        string root = Directory.CreateTempSubdirectory("drive-key").FullName;
        string secrets = Directory.CreateDirectory(Path.Combine(root, "secrets")).FullName;
        string keyPath = Path.Combine(secrets, "google-drive-service-account.json");
        File.WriteAllText(keyPath, "{}");

        string resolved = GoogleDriveLocation.ResolveServiceAccountPath(
            root,
            "/secrets/google-drive-service-account.json");

        Assert.Equal(Path.GetFullPath(keyPath), resolved);
    }

    [Fact]
    public void ResolveParentFolderId_WhenRootFolderIdIsBlank_Throws()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
            GoogleDriveLocation.ResolveParentFolderId(null, "  "));

        Assert.Contains("root folder", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResolveParentFolderId_WhenParentIsMissing_UsesConfiguredRoot()
    {
        string parent = GoogleDriveLocation.ResolveParentFolderId(null, "folder-id");

        Assert.Equal("folder-id", parent);
    }
}
