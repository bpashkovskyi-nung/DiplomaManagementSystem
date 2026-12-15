using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests;

public sealed class PersistentDataProtectionTests
{
    [Fact]
    public void Registration_MissingConnectionString_FailsClosed()
    {
        ServiceCollection services = new();
        IConfiguration configuration = new ConfigurationBuilder().Build();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            services.AddPersistentDataProtection(configuration, new TestEnvironment()));

        Assert.Contains("DefaultConnection", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Registration_ConfiguresDedicatedDatabaseAndStableDiscriminator()
    {
        ServiceCollection services = new();
        services.AddLogging();
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=test;Username=test",
            }).Build();
        services.AddPersistentDataProtection(configuration, new TestEnvironment());
        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        DataProtectionKeyDbContext database = scope.ServiceProvider.GetRequiredService<DataProtectionKeyDbContext>();
        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", database.Database.ProviderName);
        Assert.Equal("DiplomaManagementSystem.Web", provider.GetRequiredService<IOptions<DataProtectionOptions>>()
            .Value.ApplicationDiscriminator);
        Assert.IsType<DataProtectionInitializer>(scope.ServiceProvider.GetRequiredService<IDataProtectionInitializer>());
    }

    [Fact]
    public void Registration_NonWindowsProduction_FailsClosed()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=test" })
            .Build();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddPersistentDataProtection(configuration,
                new TestEnvironment { EnvironmentName = Environments.Production }));
        Assert.Contains("DPAPI", error.Message, StringComparison.Ordinal);
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "DiplomaManagementSystem.Web";
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ContentRootPath { get; set; } = "";
        public string WebRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
