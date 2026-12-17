using DiplomaManagementSystem.Application.Notifications.Contracts;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class AreaAuthorizationEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task AuthenticatedUsers_CannotCrossRoleBoundaries()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        using HttpClient student = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);
        using HttpClient supervisor = IntegrationTestWebClient.CreateClient(factory, scenario.SupervisorId);

        foreach ((HttpClient client, string path) in new[]
                 {
                     (student, "/Employee/Supervisor/Progress"),
                     (student, "/SuperAdmin/Departments"),
                     (supervisor, "/Student/Diploma"),
                     (supervisor, "/Secretary/Dashboard"),
                 })
        {
            using HttpResponseMessage response = await client.GetAsync(path);
            Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Account/AccessDenied", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Unauthenticated_StudentArea_RedirectsToLogin()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        HttpClient client = IntegrationTestWebClient.CreateClient(factory);

        HttpResponseMessage response = await client.GetAsync("/Student/Diploma");

        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Student_CannotAccessSecretaryDashboard_RedirectsToAccessDenied()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);

        HttpResponseMessage response = await client.GetAsync("/Secretary/Dashboard");

        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/AccessDenied", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Secretary_WithoutSessionCookie_RedirectsToSelectSession()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SecretaryId);

        HttpResponseMessage response = await client.GetAsync("/Secretary/Dashboard");

        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Secretary/Diplomas", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);

        HttpResponseMessage diplomas = await client.GetAsync(response.Headers.Location);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, diplomas.StatusCode);
        Assert.Contains("/Secretary/Session", diplomas.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
