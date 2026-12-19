using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.Configuration;

using Microsoft.AspNetCore.Builder;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests;

public sealed class FeatureConfigurationTests
{
    [Fact]
    public void SharedDefaults_EnableMultiTenant()
    {
        WebApplicationBuilder builder = CreateBuilder();
        builder.AddFeatureDefaults();

        Assert.True(builder.Configuration.GetValue<bool>("Features:MultiTenant"));
    }

    [Fact]
    public void EnvironmentOverride_DisablesBoundMultiTenant()
    {
        string prefix = $"DmsTest{Guid.NewGuid():N}_";
        string variable = $"{prefix}Features__MultiTenant";
        try
        {
            Environment.SetEnvironmentVariable(variable, "false");
            WebApplicationBuilder builder = CreateBuilder();
            builder.Configuration.AddEnvironmentVariables(prefix);
            builder.AddFeatureDefaults();
            ServiceCollection services = new();
            services.Configure<FeatureFlagsOptions>(builder.Configuration.GetSection("Features"));
            using ServiceProvider provider = services.BuildServiceProvider();

            Assert.False(provider.GetRequiredService<IOptions<FeatureFlagsOptions>>().Value.MultiTenant);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    private static WebApplicationBuilder CreateBuilder() => WebApplication.CreateBuilder(new WebApplicationOptions
    {
        ContentRootPath = Path.Combine(FindRepositoryRoot(), "src", "DiplomaManagementSystem.Web"),
        EnvironmentName = "FeatureConfigurationTest",
    });

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "src", "DiplomaManagementSystem.Web", "features.json")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Не знайдено features.json проєкту.");
    }
}
