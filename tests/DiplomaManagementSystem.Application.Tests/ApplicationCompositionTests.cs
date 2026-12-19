using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Domain.Services;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Application.Tests;

public sealed class ApplicationCompositionTests
{
    [Fact]
    public void AddApplication_ConfigurationAndScopes_ResolveExpectedLifetimes()
    {
        ServiceCollection services = new();
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Features:MultiTenant"] = "true" })
            .Build();
        services.AddSingleton(configuration);
        services.AddApplication();
        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();

        Assert.True(first.ServiceProvider.GetRequiredService<IOptions<FeatureFlagsOptions>>().Value.MultiTenant);
        Assert.Same(first.ServiceProvider.GetRequiredService<DiplomaLifecycleService>(),
            second.ServiceProvider.GetRequiredService<DiplomaLifecycleService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<IArchiveGuard>(),
            first.ServiceProvider.GetRequiredService<IArchiveGuard>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<IArchiveGuard>(),
            second.ServiceProvider.GetRequiredService<IArchiveGuard>());
        Assert.Same(first.ServiceProvider.GetRequiredService<IDiplomaStatusNotificationQueue>(),
            second.ServiceProvider.GetRequiredService<IDiplomaStatusNotificationQueue>());
    }
}
