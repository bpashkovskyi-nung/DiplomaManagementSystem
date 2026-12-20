using System.Net;

using DiplomaManagementSystem.Application.Notifications.Contracts;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class SecretaryDiplomaListEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task GetDiplomaList_WithSessionCookie_ReturnsSuccessAndShowsStudent()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SecretaryId);
        IntegrationTestWebClient.SetSecretarySessionCookie(client, scenario.SessionId);

        HttpResponseMessage response = await client.GetAsync("/Secretary/Diplomas");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Student One", html, StringComparison.Ordinal);
        string decoded = WebUtility.HtmlDecode(html);
        Assert.Matches(@"<title>\s*[^\s<][^<]*</title>", decoded);
        Assert.Contains("Система випускових робіт", decoded, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"search\"", decoded, StringComparison.Ordinal);
        foreach (string field in new[] { "lifecycleStatus", "studyGroupId", "supervisorId", "reviewerId" })
        {
            Assert.Contains($"name=\"{field}\"", decoded, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task GetDiplomaList_WithSearchFilter_ReturnsMatchingStudent()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SecretaryId);
        IntegrationTestWebClient.SetSecretarySessionCookie(client, scenario.SessionId);

        HttpResponseMessage response = await client.GetAsync("/Secretary/Diplomas?search=Student%20One");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Student One", html, StringComparison.Ordinal);
    }
}
