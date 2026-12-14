using System.Net;

using DiplomaManagementSystem.Application;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class SupervisorDetailsEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task GetDetails_AfterTopicApproved_ReturnsReadOnlyDiplomaCard()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope setupScope = fixture.CreateProvider().CreateAsyncScope();
        await WorkflowScenarioRunner.RunTopicApprovalAsync(setupScope.ServiceProvider, scenario);

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SupervisorId);

        HttpResponseMessage response = await client.GetAsync($"/Employee/Supervisor/Details/{scenario.DiplomaId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Student One", html, StringComparison.Ordinal);
        IntegrationTestHtmlAssertions.AssertContainsText(html, EmployeePageTitles.MyStudentsNav);
        IntegrationTestHtmlAssertions.AssertContainsText(html, "Завідувач затвердив тему");
        IntegrationTestHtmlAssertions.AssertContainsText(html, EmployeePageTitles.Home);
        Assert.DoesNotContain("Допустити до захисту", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
        Assert.DoesNotContain("Призначити рецензента", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
        AssertUnifiedWorkProgress(html);
    }

    [Fact]
    public async Task GetDepartmentDetails_RendersUnifiedWorkflowAndTimeline()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope setupScope = fixture.CreateProvider().CreateAsyncScope();
        await WorkflowScenarioRunner.RunTopicApprovalAsync(setupScope.ServiceProvider, scenario);

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.HeadId);

        HttpResponseMessage response = await client.GetAsync($"/Employee/Diplomas/Details/{scenario.DiplomaId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        AssertUnifiedWorkProgress(html);
        IntegrationTestHtmlAssertions.AssertContainsText(html, "Завідувач затвердив тему");
    }

    [Fact]
    public async Task GetDetails_ForAnotherSupervisor_ReturnsNotFound()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope setupScope = fixture.CreateProvider().CreateAsyncScope();
        await WorkflowScenarioRunner.RunTopicApprovalAsync(setupScope.ServiceProvider, scenario);

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.ReviewerId);

        HttpResponseMessage response = await client.GetAsync($"/Employee/Supervisor/Details/{scenario.DiplomaId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static void AssertUnifiedWorkProgress(string html)
    {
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
    }
}
