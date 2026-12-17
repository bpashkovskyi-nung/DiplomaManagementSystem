using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Options;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Identity;

public sealed class BootstrapAdminSeederTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task StartAsync_NoAdminEmail_SkipsWithoutResolvingServices(string email)
    {
        using ServiceProvider provider = new ServiceCollection().BuildServiceProvider();
        BootstrapAdminSeeder seeder = new(
            provider,
            Microsoft.Extensions.Options.Options.Create(new BootstrapOptions { AdminEmail = email }),
            NullLogger<BootstrapAdminSeeder>.Instance);

        await seeder.StartAsync(CancellationToken.None);
        await seeder.StopAsync(CancellationToken.None);
    }
}
