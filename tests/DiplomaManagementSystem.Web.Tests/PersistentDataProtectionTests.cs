using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Claims;
using System.Security.Principal;
using System.Xml;
using System.Xml.Linq;

using DiplomaManagementSystem.Application.Identity;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Net.Http.Headers;

namespace DiplomaManagementSystem.Web.Tests;

public sealed class PersistentDataProtectionTests : IDisposable
{
    private readonly string root = Path.Combine(
        OperatingSystem.IsWindows() ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) : Path.GetTempPath(),
        $"diploma-dp-{Guid.NewGuid():N}");

    [Fact]
    public void DefaultKeyPath_SameSite_IsStableAndUnderCommonData()
    {
        string commonData = Path.Combine(root, "common-data");
        string contentRoot = Path.Combine(root, "site");

        string first = DataProtectionConfiguration.GetDefaultKeyPath(commonData, contentRoot);
        string second = DataProtectionConfiguration.GetDefaultKeyPath(commonData, contentRoot);

        Assert.Equal(first, second);
        Assert.Equal(commonData, Path.GetDirectoryName(first));
        Assert.False(Directory.Exists(commonData));
    }

    [Fact]
    public void DefaultKeyPath_EquivalentContentRoots_UseSameRing()
    {
        string commonData = Path.Combine(root, "common-data");
        string contentRoot = Path.Combine(root, "site");
        string equivalentRoot = Path.Combine(root, "unused", "..", "site") + Path.DirectorySeparatorChar;

        string expected = DataProtectionConfiguration.GetDefaultKeyPath(commonData, contentRoot);

        Assert.Equal(expected, DataProtectionConfiguration.GetDefaultKeyPath(commonData, equivalentRoot));
        Assert.Equal(expected, DataProtectionConfiguration.GetDefaultKeyPath(commonData, contentRoot.ToUpperInvariant()));
    }

    [Fact]
    public void DefaultKeyPath_DifferentSites_UseDifferentRings()
    {
        string commonData = Path.Combine(root, "common-data");

        string first = DataProtectionConfiguration.GetDefaultKeyPath(commonData, Path.Combine(root, "site-one"));
        string second = DataProtectionConfiguration.GetDefaultKeyPath(commonData, Path.Combine(root, "site-two"));

        Assert.NotEqual(first, second);
        Assert.Equal(commonData, Path.GetDirectoryName(first));
        Assert.Equal(commonData, Path.GetDirectoryName(second));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("relative-common-data")]
    public void DefaultKeyPath_InvalidCommonData_FailsClosed(string? commonData)
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            DataProtectionConfiguration.GetDefaultKeyPath(commonData!, Path.Combine(root, "site")));

        Assert.Contains("CommonApplicationData", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AncestorRights_VolumeRoot_ExcludesOnlyDelete(bool isVolumeRoot)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        FileSystemRights rights = DataProtectionConfiguration.GetUnsafeAncestorRights(isVolumeRoot);
        FileSystemRights expected = FileSystemRights.DeleteSubdirectoriesAndFiles |
                                    FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        if (!isVolumeRoot)
        {
            expected |= FileSystemRights.Delete;
        }

        Assert.Equal(expected, rights);
    }

    [Theory]
    [InlineData(@"C:\keys", true)]
    [InlineData(@"z:/site/keys", true)]
    [InlineData(@"C:\", true)]
    [InlineData(@"\\server\share\keys", false)]
    [InlineData(@"\\?\C:\keys", false)]
    [InlineData(@"\\.\C:\keys", false)]
    [InlineData(@"C:keys", false)]
    [InlineData(@"\keys", false)]
    [InlineData("relative/keys", false)]
    [InlineData(@"C:\keys:stream", false)]
    public void WindowsDrivePath_OnlyStandardAbsolutePaths_AreAccepted(string path, bool expected)
    {
        Assert.Equal(expected, DataProtectionConfiguration.IsStandardWindowsDrivePath(path));
    }

    [Fact]
    public void Registration_WindowsLocalDrive_VerifiesAndPersistsKeys()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string ring = Path.Combine(root, "keys");
        using ServiceProvider provider = CreateProvider(ring);
        Assert.NotEmpty(Directory.GetFiles(ring, "key-*.xml"));
    }

    [Fact]
    public async Task Cookie_IndependentProvidersWithSharedRing_RemainsValid()
    {
        string ring = Path.Combine(root, "keys");
        string cookie;
        using (ServiceProvider first = CreateProvider(ring))
        {
            cookie = await SignInAsync(first, DateTimeOffset.UtcNow.AddMinutes(10));
        }

        using ServiceProvider second = CreateProvider(ring);
        AuthenticateResult result = await AuthenticateAsync(second, cookie);
        Assert.True(result.Succeeded);
        Assert.Equal("test-user", result.Principal?.Identity?.Name);
        Assert.NotEmpty(Directory.GetFiles(ring, "key-*.xml"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cookie_IncompatibleRingOrApplication_IsRejected(bool changeApplication)
    {
        string ring = Path.Combine(root, "keys");
        string cookie;
        using (ServiceProvider first = CreateProvider(ring))
        {
            cookie = await SignInAsync(first, DateTimeOffset.UtcNow.AddMinutes(10));
        }

        using ServiceProvider second = CreateProvider(
            changeApplication ? ring : Path.Combine(root, "other-keys"),
            changeApplication ? "OtherApplication" : null);
        Assert.False((await AuthenticateAsync(second, cookie)).Succeeded);
    }

    [Fact]
    public async Task Cookie_ExpiredTicket_IsRejectedByMiddleware()
    {
        using ServiceProvider provider = CreateProvider(Path.Combine(root, "keys"));
        string cookie = await SignInAsync(provider, DateTimeOffset.UtcNow.AddMinutes(-5));
        Assert.False((await AuthenticateAsync(provider, cookie)).Succeeded);
    }

    [Fact]
    public async Task Logout_ValidCookie_DeletesBrowserCookie()
    {
        using ServiceProvider provider = CreateProvider(Path.Combine(root, "keys"));
        string cookie = await SignInAsync(provider, DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.True((await AuthenticateAsync(provider, cookie)).Succeeded);
        using IServiceScope scope = provider.CreateScope();
        DefaultHttpContext context = CreateContext(scope.ServiceProvider, cookie);
        await context.SignOutAsync(IdentityConstants.ApplicationScheme);
        SetCookieHeaderValue deleted = SetCookieHeaderValue.Parse(context.Response.Headers.SetCookie.ToString());
        Assert.Equal(".AspNetCore.Identity.Application", deleted.Name.ToString());
        Assert.Empty(deleted.Value.ToString());
        Assert.True(deleted.Expires < DateTimeOffset.UtcNow);
        Assert.False((await AuthenticateAsync(provider, null)).Succeeded);
    }

    [Theory]
    [InlineData("relative")]
    [InlineData("inside")]
    [InlineData("file")]
    public void Registration_InvalidStorage_FailsBeforeProtection(string kind)
    {
        string contentRoot = Path.Combine(root, "content");
        Directory.CreateDirectory(contentRoot);
        string path = kind switch
        {
            "relative" => "relative-keys",
            "inside" => Path.Combine(contentRoot, "keys"),
            _ => Path.Combine(root, "not-directory")
        };
        if (kind == "file")
        {
            File.WriteAllText(path, "test");
        }

        Exception? error = Record.Exception(() => CreateProvider(path));
        Assert.NotNull(error);
        Assert.True(error is InvalidOperationException or IOException);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Startup_KeyRotationDuringVerification_RetriesOrFailsWithinLimit(bool continuousRotation)
    {
        string ring = Path.Combine(root, "keys");
        using ServiceProvider original = CreateProvider(ring);
        RotatingKeyManager manager = new(original.GetRequiredService<IKeyManager>(), continuousRotation);

        if (continuousRotation)
        {
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(
                () => CreateProvider(ring, keyManager: manager));
            Assert.Contains("changed repeatedly", error.Message, StringComparison.Ordinal);
            Assert.Equal(3, manager.ReadCount);
        }
        else
        {
            using ServiceProvider verified = CreateProvider(ring, keyManager: manager);
            Assert.True(manager.ReadCount >= 2);
        }
    }

    [Fact]
    public void Startup_MalformedKeyDocument_FailsClosed()
    {
        string ring = Path.Combine(root, "keys");
        using (ServiceProvider provider = CreateProvider(ring))
        {
        }

        string key = Assert.Single(Directory.GetFiles(ring, "key-*.xml"));
        File.WriteAllText(key, "<key");
        Assert.Throws<XmlException>(() => CreateProvider(ring));
    }

    [Fact]
    public void Startup_WindowsPlaintextKey_FailsClosed()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string ring = Path.Combine(root, "keys");
        using (ServiceProvider provider = CreateProvider(ring))
        {
        }

        string key = Assert.Single(Directory.GetFiles(ring, "key-*.xml"));
        XDocument document = XDocument.Load(key);
        XNamespace protection = "http://schemas.asp.net/2015/03/dataProtection";
        XElement secret = Assert.Single(document.Descendants(protection + "encryptedSecret"));
        secret.ReplaceWith(new XElement("masterKey", new XElement("value", "test")));
        document.Save(key);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => CreateProvider(ring));
        Assert.Contains("DPAPI", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Startup_WindowsUndecryptableKey_FailsClosed()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string ring = Path.Combine(root, "keys");
        using (ServiceProvider provider = CreateProvider(ring))
        {
        }

        string key = Assert.Single(Directory.GetFiles(ring, "key-*.xml"));
        XDocument document = XDocument.Load(key);
        XNamespace protection = "http://schemas.asp.net/2015/03/dataProtection";
        XElement secret = Assert.Single(document.Descendants(protection + "encryptedSecret"));
        secret.ReplaceNodes(new XElement("encryptedKey", "AAAA"));
        document.Save(key);

        Assert.NotNull(Record.Exception(() => CreateProvider(ring)));
    }

    [Fact]
    public void Registration_WindowsUntrustedAncestorPermissions_FailsClosed()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        Directory.CreateDirectory(root);
        DirectoryInfo ancestor = new(root);
        DirectorySecurity security = ancestor.GetAccessControl();
        SecurityIdentifier everyone = new(WellKnownSidType.WorldSid, null);
        security.AddAccessRule(new FileSystemAccessRule(everyone, FileSystemRights.Delete,
            AccessControlType.Allow));
        ancestor.SetAccessControl(security);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => CreateProvider(Path.Combine(root, "keys")));
        Assert.Contains("ancestor", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Registration_WindowsTransientFileIsIgnoredButUntrustedKeyFails()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string ring = Path.Combine(root, "keys");
        using (ServiceProvider provider = CreateProvider(ring))
        {
        }

        string transient = Path.Combine(ring, "rotation.tmp");
        File.WriteAllText(transient, "temporary");
        AddUntrustedReadPermission(transient);
        using (ServiceProvider provider = CreateProvider(ring))
        {
        }

        string key = Assert.Single(Directory.GetFiles(ring, "key-*.xml"));
        AddUntrustedReadPermission(key);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => CreateProvider(ring));
        Assert.Contains("accessible only", error.Message, StringComparison.Ordinal);
    }

    [SupportedOSPlatform("windows")]
    private static void AddUntrustedReadPermission(string path)
    {
        FileInfo file = new(path);
        FileSecurity security = file.GetAccessControl();
        security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid, null),
            FileSystemRights.Read, AccessControlType.Allow));
        file.SetAccessControl(security);
    }

    [Fact]
    public void Registration_WindowsAncestorJunction_FailsClosed()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        Directory.CreateDirectory(root);
        string target = Path.Combine(root, "target");
        string junction = Path.Combine(root, "junction");
        Directory.CreateDirectory(target);
        ProcessStartInfo start = new("cmd.exe", $"/c mklink /J \"{junction}\" \"{target}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using Process process = Process.Start(start)!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
        try
        {
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(
                () => CreateProvider(Path.Combine(junction, "keys")));
            Assert.Contains("reparse", error.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            // Delete the junction itself without traversing its target.
            Directory.Delete(junction, recursive: false);
        }
    }

    private ServiceProvider CreateProvider(string ring, string? applicationName = null, IKeyManager? keyManager = null)
    {
        string contentRoot = Path.Combine(root, "content");
        Directory.CreateDirectory(contentRoot);
        TestEnvironment environment = new() { ContentRootPath = contentRoot };
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["DataProtection:KeysPath"] = ring }).Build();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddPersistentDataProtection(configuration, environment);
        if (keyManager is not null)
        {
            services.AddSingleton(keyManager);
        }

        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>();
        // Security-stamp database validation is outside these key-ring tests.
        services.Configure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, options =>
            options.Events = new CookieAuthenticationEvents());
        services.AddGoogleAuthentication(configuration);
        if (applicationName is not null)
        {
            services.AddDataProtection().SetApplicationName(applicationName);
        }

        ServiceProvider provider = services.BuildServiceProvider();
        DataProtectionConfiguration.VerifyProtection(provider);
        return provider;
    }

    private static async Task<string> SignInAsync(ServiceProvider provider, DateTimeOffset expires)
    {
        using IServiceScope scope = provider.CreateScope();
        DefaultHttpContext context = CreateContext(scope.ServiceProvider, null);
        ClaimsPrincipal principal = new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "test-user")], "Cookies"));
        await context.SignInAsync(IdentityConstants.ApplicationScheme, principal,
            new AuthenticationProperties { IssuedUtc = expires.AddMinutes(-10), ExpiresUtc = expires });
        SetCookieHeaderValue cookie = SetCookieHeaderValue.Parse(context.Response.Headers.SetCookie.ToString());
        return $"{cookie.Name}={cookie.Value}";
    }

    private static async Task<AuthenticateResult> AuthenticateAsync(ServiceProvider provider, string? cookie)
    {
        using IServiceScope scope = provider.CreateScope();
        return await CreateContext(scope.ServiceProvider, cookie).AuthenticateAsync(
            IdentityConstants.ApplicationScheme);
    }

    private static DefaultHttpContext CreateContext(IServiceProvider services, string? cookie)
    {
        DefaultHttpContext context = new() { RequestServices = services };
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost");
        if (cookie is not null)
        {
            context.Request.Headers.Cookie = cookie;
        }

        return context;
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class RotatingKeyManager(IKeyManager inner, bool continuousRotation) : IKeyManager
    {
        public int ReadCount { get; private set; }

        public IKey CreateNewKey(DateTimeOffset activationDate, DateTimeOffset expirationDate) =>
            inner.CreateNewKey(activationDate, expirationDate);

        public IReadOnlyCollection<IKey> GetAllKeys()
        {
            IReadOnlyCollection<IKey> keys = inner.GetAllKeys();
            ReadCount++;
            if (ReadCount == 1 || continuousRotation)
            {
                DateTimeOffset activation = DateTimeOffset.UtcNow.AddDays(2);
                inner.CreateNewKey(activation, activation.AddDays(90));
            }

            return keys;
        }

        public CancellationToken GetCacheExpirationToken() => inner.GetCacheExpirationToken();

        public void RevokeKey(Guid keyId, string? reason = null) => inner.RevokeKey(keyId, reason);

        public void RevokeAllKeys(DateTimeOffset revocationDate, string? reason = null) =>
            inner.RevokeAllKeys(revocationDate, reason);
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "DiplomaManagementSystem.Web";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
