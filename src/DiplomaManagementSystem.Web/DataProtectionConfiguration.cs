using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Xml;
using System.Xml.Linq;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;

namespace DiplomaManagementSystem.Web;

internal static class DataProtectionConfiguration
{
    private const string ApplicationName = "DiplomaManagementSystem.Web";
    private const int KeyRingReadAttempts = 3;

    public static IServiceCollection AddPersistentDataProtection(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        string? configuredPath = configuration["DataProtection:KeysPath"];
        if (configuredPath is not null && !Path.IsPathFullyQualified(configuredPath))
        {
            throw new InvalidOperationException("DataProtection:KeysPath must be an absolute path.");
        }

        string path = configuredPath ?? (OperatingSystem.IsWindows()
            ? GetDefaultKeyPath(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                environment.ContentRootPath)
            : Path.Combine(environment.ContentRootPath, "App_Data", "DataProtection-Keys"));
        if (OperatingSystem.IsWindows())
        {
            VerifyLocalWindowsPath(path);
        }

        DirectoryInfo directory = new(Path.GetFullPath(path));
        if ((configuredPath is not null || OperatingSystem.IsWindows()) &&
            IsWithinContentRoot(directory.FullName, environment.ContentRootPath))
        {
            throw new InvalidOperationException("The Data Protection key path must be outside the content root.");
        }

        if (OperatingSystem.IsWindows())
        {
            try
            {
                PrepareWindowsDirectory(directory);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException(
                    "Data Protection key directory preparation failed. Check IIS identity access and directory ACLs.",
                    exception);
            }
        }
        else
        {
            if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
            {
                throw new InvalidOperationException(
                    "Persistent Data Protection requires Windows DPAPI in this deployment. " +
                    "Configure a supported key encryption mechanism before running in production.");
            }

            directory.Create();
        }

        try
        {
            VerifyWritable(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                "The Data Protection key directory is not writable. Check the process identity permissions.", exception);
        }

        services.AddSingleton(new KeyRingDirectory(directory));

        IDataProtectionBuilder builder = services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToFileSystem(directory);

        if (OperatingSystem.IsWindows())
        {
            builder.ProtectKeysWithDpapi(protectToLocalMachine: true);
        }

        return services;
    }

    internal static string GetDefaultKeyPath(string commonData, string contentRoot)
    {
        if (string.IsNullOrWhiteSpace(commonData) || !Path.IsPathFullyQualified(commonData))
        {
            throw new InvalidOperationException("Windows CommonApplicationData is unavailable.");
        }

        string normalizedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(contentRoot)).ToUpperInvariant();
        string rootHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedRoot)));
        return Path.Combine(commonData, $"DiplomaManagementSystem-DataProtection-{rootHash}");
    }

    internal static bool IsStandardWindowsDrivePath(string path)
    {
        return path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' &&
               (path[2] == '\\' || path[2] == '/') &&
               !path.Skip(2).Any(character => character < ' ' || character is ':' or '<' or '>' or '"' or '|' or '?' or '*');
    }

    [SupportedOSPlatform("windows")]
    private static void VerifyLocalWindowsPath(string path)
    {
        if (!IsStandardWindowsDrivePath(path) || new DriveInfo($"{path[0]}:\\").DriveType != DriveType.Fixed)
        {
            throw new InvalidOperationException(
                "The Data Protection key path must use a standard local fixed drive path.");
        }

        // A substituted drive can report Fixed while hiding the actual path ancestors.
        char[] target = new char[32768];
        uint length = QueryDosDevice($"{path[0]}:", target, target.Length);
        const string volumePrefix = @"\Device\HarddiskVolume";
        int terminator = Array.IndexOf(target, '\0');
        string device = terminator < 0 ? "" : new string(target, 0, terminator);
        if (length == 0 || !device.StartsWith(volumePrefix, StringComparison.OrdinalIgnoreCase) ||
            device.Length == volumePrefix.Length || !device[volumePrefix.Length..].All(char.IsAsciiDigit))
        {
            throw new InvalidOperationException("The Data Protection key drive must map directly to a local volume.");
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "QueryDosDeviceW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint QueryDosDevice(string deviceName, [Out] char[] targetPath, int maxLength);

    private static bool IsWithinContentRoot(string path, string contentRoot)
    {
        string relative = Path.GetRelativePath(contentRoot, path);
        return relative == "." ||
               (!Path.IsPathRooted(relative) && relative != ".." &&
                !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                !relative.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal));
    }

    public static void VerifyProtection(IServiceProvider services)
    {
        DirectoryInfo directory = services.GetRequiredService<KeyRingDirectory>().Directory;
        IKeyManager keyManager = services.GetRequiredService<IKeyManager>();
        bool verified = false;
        for (int attempt = 0; attempt < KeyRingReadAttempts; attempt++)
        {
            FileInfo[] files = directory.GetFiles("*.xml");
            HashSet<Guid> persistedIds = ReadKeyIds(files);
            IReadOnlyCollection<IKey> keys = keyManager.GetAllKeys();
            if (!HaveSameFileNames(files, directory.GetFiles("*.xml")))
            {
                continue;
            }

            if (!persistedIds.SetEquals(keys.Select(key => key.KeyId)) || keys.Any(key => key.CreateEncryptor() is null))
            {
                throw new InvalidOperationException("The persisted Data Protection keys could not all be read and decrypted.");
            }

            verified = true;
            break;
        }

        if (!verified)
        {
            throw new InvalidOperationException("The Data Protection key ring changed repeatedly during verification.");
        }

        IDataProtector protector = services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("StartupKeyRingCheck");
        const string probe = "key-ring-check";
        if (protector.Unprotect(protector.Protect(probe)) != probe)
        {
            throw new InvalidOperationException("The Data Protection key ring could not be verified.");
        }
    }

    private static bool HaveSameFileNames(FileInfo[] first, FileInfo[] second) =>
        first.Select(file => file.Name).Order(StringComparer.Ordinal)
            .SequenceEqual(second.Select(file => file.Name).Order(StringComparer.Ordinal), StringComparer.Ordinal);

    private static HashSet<Guid> ReadKeyIds(FileInfo[] files)
    {
        HashSet<Guid> ids = [];
        foreach (FileInfo file in files)
        {
            using XmlReader reader = XmlReader.Create(file.FullName, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
            });
            XElement root = XDocument.Load(reader).Root
                ?? throw new InvalidOperationException("The Data Protection key ring contains an empty XML document.");
            if (root.Name == "revocation" && file.Name.StartsWith("revocation-", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (root.Name != "key" || !Guid.TryParse((string?)root.Attribute("id"), out Guid id) ||
                !string.Equals(file.Name, $"key-{id:D}.xml", StringComparison.OrdinalIgnoreCase) || !ids.Add(id))
            {
                throw new InvalidOperationException("The Data Protection key ring contains an invalid key document.");
            }

            if (OperatingSystem.IsWindows())
            {
                XNamespace protection = "http://schemas.asp.net/2015/03/dataProtection";
                XElement[] secrets = root.Descendants(protection + "encryptedSecret").ToArray();
                string[] decryptor = ((string?)secrets.SingleOrDefault()?.Attribute("decryptorType") ?? "")
                    .Split(',', StringSplitOptions.TrimEntries);
                if (secrets.Length != 1 || decryptor.Length < 2 ||
                    decryptor[0] != "Microsoft.AspNetCore.DataProtection.XmlEncryption.DpapiXmlDecryptor" ||
                    decryptor[1] != "Microsoft.AspNetCore.DataProtection" ||
                    root.Descendants().Any(element => element.Name.LocalName == "masterKey"))
                {
                    throw new InvalidOperationException("Windows Data Protection keys must be encrypted with DPAPI.");
                }
            }
        }

        return ids;
    }

    private sealed record KeyRingDirectory(DirectoryInfo Directory);

    private static void VerifyWritable(DirectoryInfo directory)
    {
        string probePath = Path.Combine(directory.FullName, $".write-check-{Guid.NewGuid():N}");
        using FileStream probe = new(probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1,
            FileOptions.DeleteOnClose);
        probe.WriteByte(0);
        probe.Flush();
    }

    [SupportedOSPlatform("windows")]
    private static void PrepareWindowsDirectory(DirectoryInfo directory)
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        SecurityIdentifier processSid = identity.User
            ?? throw new InvalidOperationException("The process identity has no Windows SID.");
        SecurityIdentifier systemSid = new(WellKnownSidType.LocalSystemSid, null);
        SecurityIdentifier adminSid = new(WellKnownSidType.BuiltinAdministratorsSid, null);
        SecurityIdentifier[] trusted = [processSid, systemSid, adminSid];
        SecurityIdentifier trustedInstaller = new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");
        VerifyWindowsAncestors(directory, [.. trusted, trustedInstaller]);

        if (!directory.Exists)
        {
            directory.Parent?.Create();
            DirectorySecurity security = new();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            foreach (SecurityIdentifier sid in trusted)
            {
                security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None, AccessControlType.Allow));
            }

            directory.Create(security);
        }

        VerifyWindowsAncestors(directory, [.. trusted, trustedInstaller]);
        VerifyWindowsAcl(directory, trusted);
        foreach (FileInfo file in directory.EnumerateFiles("*.xml"))
        {
            VerifyWindowsAcl(file, trusted);
        }
    }

    [SupportedOSPlatform("windows")]
    private static void VerifyWindowsAncestors(DirectoryInfo directory, SecurityIdentifier[] trusted)
    {
        for (DirectoryInfo? parent = directory.Parent; parent is not null; parent = parent.Parent)
        {
            parent.Refresh();
            if (!parent.Exists)
            {
                continue;
            }

            if ((parent.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException("The Data Protection key path cannot traverse reparse points.");
            }

            DirectorySecurity security = parent.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);
            IdentityReference? owner = security.GetOwner(typeof(SecurityIdentifier));
            bool unsafeOwner = owner is not SecurityIdentifier ownerSid || !trusted.Contains(ownerSid);
            FileSystemRights dangerous = GetUnsafeAncestorRights(isVolumeRoot: parent.Parent is null);
            bool unsafeAccess = security.GetAccessRules(includeExplicit: true, includeInherited: true,
                    targetType: typeof(SecurityIdentifier))
                .Cast<FileSystemAccessRule>()
                .Any(rule => rule.AccessControlType == AccessControlType.Allow &&
                    (rule.PropagationFlags & PropagationFlags.InheritOnly) == 0 &&
                    (rule.FileSystemRights & dangerous) != 0 &&
                    !trusted.Contains((SecurityIdentifier)rule.IdentityReference));
            if (unsafeOwner || unsafeAccess)
            {
                throw new InvalidOperationException(
                    "A Data Protection key path ancestor permits untrusted ownership or replacement. " +
                    "Provision the path under a protected directory.");
            }
        }
    }

    [SupportedOSPlatform("windows")]
    internal static FileSystemRights GetUnsafeAncestorRights(bool isVolumeRoot)
    {
        const FileSystemRights dangerous = FileSystemRights.DeleteSubdirectoriesAndFiles |
                                           FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        return isVolumeRoot ? dangerous : dangerous | FileSystemRights.Delete;
    }

    [SupportedOSPlatform("windows")]
    private static void VerifyWindowsAcl(FileSystemInfo entry, SecurityIdentifier[] trusted)
    {
        entry.Refresh();
        if (!entry.Exists)
        {
            throw new IOException("The Data Protection key ring entry does not exist.");
        }

        if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidOperationException("The Data Protection key directory cannot contain reparse points.");
        }

        FileSystemSecurity security = entry switch
        {
            DirectoryInfo directory => directory.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner),
            FileInfo file => file.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner),
            _ => throw new InvalidOperationException("Unexpected Data Protection key ring entry."),
        };
        IdentityReference? owner = security.GetOwner(typeof(SecurityIdentifier));
        bool unsafeOwner = owner is not SecurityIdentifier ownerSid || !trusted.Contains(ownerSid);
        bool unsafeAccess = security.GetAccessRules(includeExplicit: true, includeInherited: true,
                targetType: typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>()
            .Any(rule => rule.AccessControlType == AccessControlType.Allow &&
                !trusted.Contains((SecurityIdentifier)rule.IdentityReference));
        if (unsafeOwner || unsafeAccess)
        {
            throw new InvalidOperationException(
                "The Data Protection key ring must be owned by and accessible only to the process identity, " +
                "SYSTEM, and local Administrators. Provision its ACL before starting the application.");
        }
    }
}
