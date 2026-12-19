using System.Security.Cryptography;
using System.Text.Json;

using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Infrastructure.Storage;

using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace DiplomaManagementSystem.Application.Tests.Storage;

public sealed class GoogleDriveFactoryCredentialTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("test@example.invalid")]
    public void Create_SyntheticServiceAccount_InitializesDriveWithoutNetwork(string? impersonation)
    {
        string root = Directory.CreateTempSubdirectory("drive-credential-").FullName;
        try
        {
            using RSA key = RSA.Create(2048);
            string json = JsonSerializer.Serialize(new
            {
                type = "service_account",
                project_id = "test-project",
                private_key_id = "test-key",
                private_key = key.ExportPkcs8PrivateKeyPem(),
                client_email = "service@example.invalid",
                token_uri = "https://oauth2.googleapis.com/token",
            });
            File.WriteAllText(Path.Combine(root, "account.json"), json);
            FileStorageOptions options = new()
            {
                GoogleDrive = new() { ServiceAccountJsonPath = "account.json", ImpersonateUserEmail = impersonation },
            };
            GoogleDriveServiceFactory factory = new(
                Microsoft.Extensions.Options.Options.Create(options),
                new TestEnvironment { ContentRootPath = root });

            using var drive = factory.Create();

            Assert.Equal("Diploma Management System", drive.ApplicationName);
            using FileStream unlocked = new(Path.Combine(root, "account.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
