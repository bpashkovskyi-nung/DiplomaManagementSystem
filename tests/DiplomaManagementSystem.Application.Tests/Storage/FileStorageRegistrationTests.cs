using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Infrastructure;
using DiplomaManagementSystem.Infrastructure.Storage;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace DiplomaManagementSystem.Application.Tests.Storage;

public sealed class FileStorageRegistrationTests
{
    [Theory]
    [InlineData(null, typeof(LocalFileStorageService))]
    [InlineData("Local", typeof(LocalFileStorageService))]
    [InlineData("gOoGlE", typeof(GoogleDriveFileStorageService))]
    public void AddFileStorage_Provider_RegistersExpectedImplementation(string? provider, Type expected)
    {
        Dictionary<string, string?> values = new() { ["FileStorage:Provider"] = provider };
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        ServiceCollection services = new();
        services.AddSingleton<IHostEnvironment>(new TestEnvironment());
        services.AddLogging();

        services.AddFileStorage(configuration);

        ServiceDescriptor descriptor = Assert.Single(services, d => d.ServiceType == typeof(IFileStorageService));
        Assert.Equal(expected, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        if (expected == typeof(GoogleDriveFileStorageService))
        {
            Assert.Contains(services, d => d.ServiceType == typeof(IGoogleDriveServiceFactory));
        }
    }

    [Fact]
    public void Create_UnconfiguredServiceAccount_FailsBeforeAnyNetworkCall()
    {
        GoogleDriveServiceFactory factory = new(Microsoft.Extensions.Options.Options.Create(new FileStorageOptions()), new TestEnvironment());

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => factory.Create());

        Assert.Contains("path is not configured", error.Message);
    }

    [Fact]
    public void Create_MissingServiceAccount_FailsBeforeAnyNetworkCall()
    {
        string root = Directory.CreateTempSubdirectory("drive-factory-").FullName;
        try
        {
            FileStorageOptions options = new() { GoogleDrive = new() { ServiceAccountJsonPath = "missing.json" } };
            GoogleDriveServiceFactory factory = new(Microsoft.Extensions.Options.Options.Create(options), new TestEnvironment { ContentRootPath = root });

            FileNotFoundException error = Assert.Throws<FileNotFoundException>(() => factory.Create());

            Assert.Equal(Path.Combine(root, "missing.json"), error.FileName);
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
