using System.Net;
using System.Text.RegularExpressions;

using DiplomaManagementSystem.Application.Notifications.Contracts;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class WorkspaceNavigationEndpointTests(PostgreSqlFixture fixture)
{
    [Theory]
    [InlineData(false, "ascending", "true")]
    [InlineData(true, "descending", "false")]
    public async Task SecretaryList_SortedStudentHeader_PreservesFilterAndSession(
        bool descending, string direction, string nextDirection)
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SecretaryId);
        IntegrationTestWebClient.SetSecretarySessionCookie(client, scenario.SessionId);

        HttpResponseMessage response = await client.GetAsync($"/Secretary/Diplomas?search=Student&sort=student&descending={descending}");
        response.EnsureSuccessStatusCode();
        string html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Match header = Regex.Match(html, $@"<th\b[^>]*aria-sort=""{direction}""[^>]*>[\s\S]*?</th>");
        Assert.True(header.Success);
        Assert.Contains("search=Student", header.Value, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sort=student", header.Value, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"descending={nextDirection}", header.Value, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("id=\"app-navigation\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"sort\"", html, StringComparison.Ordinal);
    }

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
        Assert.DoesNotContain("name=\"search\"", html, StringComparison.Ordinal);
        Assert.Contains("for=\"studyGroupId\"", html, StringComparison.Ordinal);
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
        Assert.Contains("offcanvas-lg", sidebar, StringComparison.Ordinal);
        Assert.Contains("aria-controls=\"app-navigation\"", html, StringComparison.Ordinal);
        Assert.Contains("data-bs-target=\"#app-navigation\"", html, StringComparison.Ordinal);
        Assert.Contains("data-bs-dismiss=\"offcanvas\"", sidebar, StringComparison.Ordinal);
        Assert.Contains("href=\"#main-content\"", html, StringComparison.Ordinal);
        System.Text.RegularExpressions.Match navigation = System.Text.RegularExpressions.Regex.Match(
            sidebar, @"<nav\b[^>]*>[\s\S]*?</nav>");
        Assert.True(navigation.Success);
        Assert.DoesNotMatch(@">\s*Навігація\s*</", navigation.Value);
        Assert.Contains("<li", sidebar, StringComparison.Ordinal);
        Assert.DoesNotContain("app-breadcrumbs", html, StringComparison.Ordinal);
        Assert.Matches(@"<a\b(?=[^>]*\bhref=""/Secretary/Diplomas(?:[?/""]|$))(?=[^>]*\baria-current=""page"")[^>]*>", sidebar);
    }
}
