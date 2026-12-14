using System.Net;

using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class AdminSessionProgressEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task GetDetails_RendersUnifiedWorkflowAndTimeline()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();

        IEmailSender directSender = provider.GetRequiredService<IEmailSender>();
        Assert.IsType<IntegrationTestEmailSender>(directSender);

        await using AsyncServiceScope setupScope = provider.CreateAsyncScope();
        await WorkflowScenarioRunner.RunTopicApprovalAsync(setupScope.ServiceProvider, scenario);

        Guid adminId = await IntegrationAdminHelper.CreateAdminUserAsync(provider);
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        IEmailSender webSender = factory.Services.GetRequiredService<IEmailSender>();
        Assert.IsType<IntegrationTestEmailSender>(webSender);

        HttpClient client = IntegrationTestWebClient.CreateClient(factory, adminId);
        HttpResponseMessage response = await client.GetAsync($"/Admin/SessionProgress/Details/{scenario.DiplomaId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        string decodedHtml = WebUtility.HtmlDecode(html);

        Assert.Equal(1, html.Split("workflow-progress-card", StringSplitOptions.None).Length - 1);
        Assert.Contains("Хід роботи", decodedHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Прогрес підготовки", decodedHtml, StringComparison.Ordinal);
        Assert.Contains(
            "<details class=\"workflow-progress-history mt-4\" aria-label=\"Історія подій\">",
            html,
            StringComparison.Ordinal);
        Assert.Contains("<summary class=\"workflow-progress-history__summary\">", html, StringComparison.Ordinal);
        Assert.Matches("<span class=\"workflow-progress-history__count\">[0-9]+</span>", html);
        Assert.Contains("<ol class=\"student-timeline\">", html, StringComparison.Ordinal);
        Assert.Contains("workflow-step--upcoming", html, StringComparison.Ordinal);
        Assert.Contains("Очікується", decodedHtml, StringComparison.Ordinal);
        Assert.Contains("role=\"progressbar\"", html, StringComparison.Ordinal);
        IntegrationTestHtmlAssertions.AssertContainsText(html, "Завідувач затвердив тему");
    }
}
