using DiplomaManagementSystem.Application.Notifications.Contracts;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class EmailSenderIsolationTests(PostgreSqlFixture fixture)
{
    [SkippableFact]
    public async Task WebFactory_InterceptsEmailWithoutUsingProductionSender()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();

        IEmailSender sender = factory.Services.GetRequiredService<IEmailSender>();
        IntegrationTestEmailSender testSender = Assert.IsType<IntegrationTestEmailSender>(sender);
        EmailMessage message = new(
            ["integration-test@example.invalid"],
            "Integration test",
            "This message must remain inside the test host.");

        await sender.SendAsync(message);

        Assert.Equal(message, Assert.Single(testSender.Messages));
    }

    [SkippableFact]
    public async Task DirectProvider_InterceptsEmailWithoutUsingProductionSender()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();

        IEmailSender sender = provider.GetRequiredService<IEmailSender>();
        IntegrationTestEmailSender testSender = Assert.IsType<IntegrationTestEmailSender>(sender);
        EmailMessage message = new(
            ["integration-test@example.invalid"],
            "Integration test",
            "This message must remain inside the test provider.");

        await sender.SendAsync(message);

        Assert.Equal(message, Assert.Single(testSender.Messages));
    }
}
