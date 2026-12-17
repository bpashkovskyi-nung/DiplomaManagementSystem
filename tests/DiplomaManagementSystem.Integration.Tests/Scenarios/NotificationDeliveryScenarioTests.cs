using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Integration.Tests.Web;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class NotificationDeliveryScenarioTests(PostgreSqlFixture fixture)
{
    private static IDiplomaStatusNotificationPublisher CreatePublisher(IServiceProvider services)
    {
        Type publisherType = typeof(IDiplomaStatusNotificationPublisher).Assembly.GetType(
            "DiplomaManagementSystem.Application.Notifications.DiplomaStatusNotificationPublisher", true)!;
        return (IDiplomaStatusNotificationPublisher)ActivatorUtilities.CreateInstance(
            services, publisherType, Microsoft.Extensions.Options.Options.Create(new MailOptions { Enabled = true, BccAdmin = false }));
    }

    [Fact]
    public async Task Publish_TopicApproved_ResolvesStudentAndDepartmentHeadFromDatabase()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        IntegrationTestEmailSender sink = Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IApplicationDbContext database = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        string studentEmail = (await database.Users.FindAsync(scenario.StudentId))!.Email!;
        string headEmail = (await database.Users.FindAsync(scenario.HeadId))!.Email!;

        await CreatePublisher(scope.ServiceProvider).PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.TopicApprovedBySupervisor, scenario.DiplomaId, scenario.SessionId,
            scenario.StudentId, SupervisorId: scenario.SupervisorId, TopicTitle: "Test topic"));

        EmailMessage message = Assert.Single(sink.Messages);
        Assert.Equal(new[] { studentEmail, headEmail }.Order(), message.To.Order());
        Assert.Null(message.Bcc);
        Assert.Contains("Test topic", message.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_DuplicateAndMissingRecipients_DeduplicatesAndSkipsMissingEmail()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        IntegrationTestEmailSender sink = Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IApplicationDbContext database = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        string studentEmail = (await database.Users.FindAsync(scenario.StudentId))!.Email!;
        (await database.Users.FindAsync(scenario.ReviewerId))!.Email = null;
        await database.SaveChangesAsync();

        await CreatePublisher(scope.ServiceProvider).PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.ReviewerAssigned, scenario.DiplomaId, scenario.SessionId,
            scenario.StudentId, SupervisorId: scenario.StudentId, ReviewerId: scenario.ReviewerId));

        EmailMessage message = Assert.Single(sink.Messages);
        Assert.Equal(studentEmail, Assert.Single(message.To));
        Assert.Null(message.Bcc);
    }
}
