namespace DiplomaManagementSystem.Infrastructure.Storage;

internal static class GoogleDriveLocation
{
    public static string ResolveServiceAccountPath(string contentRootPath, string? configuredPath)
    {
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            throw new InvalidOperationException("Google Drive service account json path is not configured.");
        }

        string trimmed = configuredPath.Trim();
        if (Path.IsPathRooted(trimmed) && File.Exists(trimmed))
        {
            return trimmed;
        }

        string relative = trimmed.TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string contentPath = Path.GetFullPath(Path.Combine(contentRootPath, relative));
        if (File.Exists(contentPath))
        {
            return contentPath;
        }

        throw new FileNotFoundException(
            "Google Drive service account json file was not found.",
            contentPath);
    }

    public static string ResolveParentFolderId(string? parentFolderId, string? configuredRootFolderId)
    {
        if (!string.IsNullOrWhiteSpace(parentFolderId))
        {
            return parentFolderId;
        }

        if (!string.IsNullOrWhiteSpace(configuredRootFolderId))
        {
            return configuredRootFolderId;
        }

        throw new InvalidOperationException("Google Drive root folder id is not configured.");
    }
}
