using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Infrastructure;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Application.Tests.Persistence;

public sealed class PersistenceCompositionTests
{
    [Fact]
    public void AddPersistence_MissingConnection_RejectsConfiguration()
    {
        ServiceCollection services = new();
        IConfiguration configuration = new ConfigurationBuilder().Build();

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            services.AddPersistence(configuration));

        Assert.Contains("DefaultConnection", error.Message);
    }

    [Fact]
    public void AddPersistence_Configured_ResolvesScopedQueriesWithoutOpeningConnection()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=unused;Username=unused;Password=unused",
            }).Build();
        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddApplication();
        services.AddPersistence(configuration);
        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();

        ApplicationDbContext db = first.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Same(db, first.ServiceProvider.GetRequiredService<IApplicationDbContext>());
        Assert.Same(first.ServiceProvider.GetRequiredService<IDiplomaQueries>(),
            first.ServiceProvider.GetRequiredService<IDiplomaQueries>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<IDiplomaQueries>(),
            second.ServiceProvider.GetRequiredService<IDiplomaQueries>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<IAnnualRoleQueries>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<IEmployeeHomeQueries>());
        Assert.Equal(System.Data.ConnectionState.Closed, db.Database.GetDbConnection().State);
    }
}
