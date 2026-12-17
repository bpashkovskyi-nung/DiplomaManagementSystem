using System.Net;

using DiplomaManagementSystem.Application.Notifications.Contracts;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class WorkspaceNavigationEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task StudentDiploma_WithAvailableAction_ShowsActionBeforeHistory()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);

        HttpResponseMessage response = await client.GetAsync("/Student/Diploma");
        response.EnsureSuccessStatusCode();
        string html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        int actions = html.IndexOf("aria-label=\"Доступні дії\"", StringComparison.Ordinal);
        int history = html.IndexOf("aria-label=\"Історія подій\"", StringComparison.Ordinal);
        Assert.True(actions >= 0 && history > actions);
        Assert.Contains("href=\"#selectSupervisor\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"#main-content\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SecretaryList_WithSession_ShowsLabeledFiltersAndReset()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SecretaryId);
        IntegrationTestWebClient.SetSecretarySessionCookie(client, scenario.SessionId);

        HttpResponseMessage response = await client.GetAsync("/Secretary/Diplomas");
        response.EnsureSuccessStatusCode();
        string html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Contains("for=\"lifecycleStatus\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"lifecycleStatus\"", html, StringComparison.Ordinal);
        Assert.Contains("for=\"diplomaSearch\"", html, StringComparison.Ordinal);
        Assert.Contains("Скинути", html, StringComparison.Ordinal);
        Assert.Contains("Рецензент", html, StringComparison.Ordinal);
        Assert.Contains("name=\"supervisorId\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"reviewerId\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-current=\"page\"", html, StringComparison.Ordinal);
        System.Text.RegularExpressions.Match sidebarMatch = System.Text.RegularExpressions.Regex.Match(
            html, @"<aside\b[^>]*\bid=""app-navigation""[^>]*>[\s\S]*?</aside>");
        Assert.True(sidebarMatch.Success);
        string sidebar = sidebarMatch.Value;
        Assert.Contains("aria-label=\"Основна навігація\"", sidebar, StringComparison.Ordinal);
        System.Text.RegularExpressions.Match navigation = System.Text.RegularExpressions.Regex.Match(
            sidebar, @"<nav\b[^>]*>[\s\S]*?</nav>");
        Assert.True(navigation.Success);
        Assert.DoesNotMatch(@">\s*Навігація\s*</", navigation.Value);
        Assert.Contains("<li", sidebar, StringComparison.Ordinal);
        Assert.DoesNotContain("app-breadcrumbs", html, StringComparison.Ordinal);
        Assert.Matches(@"<a\b(?=[^>]*\bhref=""/Secretary/Diplomas(?:[?/""]|$))(?=[^>]*\baria-current=""page"")[^>]*>", sidebar);
    }
}
