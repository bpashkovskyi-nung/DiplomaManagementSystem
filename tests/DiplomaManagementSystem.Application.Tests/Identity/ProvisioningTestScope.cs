using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Identity;

internal sealed class ProvisioningTestScope : IDisposable
{
    private readonly ServiceProvider _provider;

    public ProvisioningTestScope()
    {
        string database = Guid.NewGuid().ToString();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(database)
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        _provider = services.BuildServiceProvider();
        Db = _provider.GetRequiredService<ApplicationDbContext>();
        Users = _provider.GetRequiredService<UserManager<ApplicationUser>>();
        Roles = _provider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        Provisioning = new UserProvisioningService(Db, Users);
    }

    public ApplicationDbContext Db { get; }

    public UserManager<ApplicationUser> Users { get; }

    public RoleManager<IdentityRole<Guid>> Roles { get; }

    public UserProvisioningService Provisioning { get; }

    public BootstrapAdminSeeder Seeder(string email) => new(
        _provider,
        Microsoft.Extensions.Options.Options.Create(new BootstrapOptions { AdminEmail = email }),
        NullLogger<BootstrapAdminSeeder>.Instance);

    public void Dispose() => _provider.Dispose();
}
