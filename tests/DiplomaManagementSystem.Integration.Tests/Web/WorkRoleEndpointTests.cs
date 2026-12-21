using System.Net;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Notifications.Contracts;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class WorkRoleEndpointTests(PostgreSqlFixture fixture)
{
    [Theory]
    [InlineData("/AdminPreview/OpenWorkRole")]
    [InlineData("/AdminPreview/Set")]
    public async Task Post_WithoutAntiforgeryToken_IsRejected(string path)
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);
        using FormUrlEncodedContent form = new(new Dictionary<string, string> { ["mode"] = "Student" });

        using HttpResponseMessage response = await client.PostAsync(path, form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OpenWorkRole_WithoutEmployeeRole_IsForbidden()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);
        using HttpResponseMessage page = await client.GetAsync("/Student/Diploma");
        page.EnsureSuccessStatusCode();
        string token = AntiforgeryTokenParser.Parse(await page.Content.ReadAsStringAsync());
        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["mode"] = "Employee",
        });

        using HttpResponseMessage response = await client.PostAsync("/AdminPreview/OpenWorkRole", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/AccessDenied", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OpenWorkRole_MultipleIdentityRoles_RedirectsWithoutImpersonation()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<ApplicationUser> users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser student = (await users.FindByIdAsync(scenario.StudentId.ToString()))!;
        Assert.True((await users.AddToRoleAsync(student, RoleNames.Employee)).Succeeded);
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);
        using HttpResponseMessage page = await client.GetAsync("/Student/Diploma");
        page.EnsureSuccessStatusCode();
        string html = await page.Content.ReadAsStringAsync();
        Assert.Contains("/AdminPreview/OpenWorkRole", html, StringComparison.OrdinalIgnoreCase);
        string token = AntiforgeryTokenParser.Parse(html);
        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["mode"] = "Employee",
        });

        using HttpResponseMessage response = await client.PostAsync("/AdminPreview/OpenWorkRole", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Employee/Diplomas", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(scenario.StudentId, student.Id);
        Assert.True(await users.IsInRoleAsync(student, RoleNames.Student));
    }
}
