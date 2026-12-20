using System.Net;
using System.Text.RegularExpressions;

using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class AlmaMaterShellEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task AnonymousHome_ShowsLoginAndKeepsModulesProtected()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using DiplomaManagementSystemWebApplicationFactory factory = CreateVerifiedFactory();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory);

        using HttpResponseMessage home = await client.GetAsync("/");
        home.EnsureSuccessStatusCode();
        string html = WebUtility.HtmlDecode(await home.Content.ReadAsStringAsync());
        Assert.Contains("lang=\"uk\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"viewport\"", html, StringComparison.Ordinal);
        Assert.Matches(@"<a\b[^>]*href=""/Account/Login""[^>]*>", html);
        Assert.Contains("href=\"#main-content\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"app-navigation\"", html, StringComparison.Ordinal);

        using HttpResponseMessage modules = await client.GetAsync("/Home/Modules");
        Assert.Equal(HttpStatusCode.Redirect, modules.StatusCode);
        Assert.Contains("/Account/Login", modules.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Modules_StudentAndEmployee_ShowOnlyTheirAvailableDestinations()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using DiplomaManagementSystemWebApplicationFactory factory = CreateVerifiedFactory();

        using HttpClient student = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);
        string studentHtml = await GetHtmlAsync(student, "/Home/Modules");
        AssertChooser(studentHtml);
        Assert.Contains("href=\"/Student/Diploma\"", studentHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/Employee/Home\"", studentHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/Secretary/Diplomas\"", studentHtml, StringComparison.Ordinal);

        using HttpClient employee = IntegrationTestWebClient.CreateClient(factory, scenario.SupervisorId);
        string employeeHtml = await GetHtmlAsync(employee, "/Home/Modules");
        AssertChooser(employeeHtml);
        Assert.Contains("href=\"/Employee/Diplomas\"", employeeHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/Student/Diploma\"", employeeHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/Secretary/Diplomas\"", employeeHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Secretary_ExistingPage_ShowsAccessibleMobileNavigationAndProtectedForm()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using DiplomaManagementSystemWebApplicationFactory factory = CreateVerifiedFactory();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SecretaryId);
        IntegrationTestWebClient.SetSecretarySessionCookie(client, scenario.SessionId);

        string modules = await GetHtmlAsync(client, "/Home/Modules");
        AssertChooser(modules);
        Assert.Contains("href=\"/Secretary/Diplomas\"", modules, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/Student/Diploma\"", modules, StringComparison.Ordinal);

        string html = await GetHtmlAsync(client, "/Secretary/Diplomas");
        Assert.Contains("class=\"app-header", html, StringComparison.Ordinal);
        Assert.Matches(@"<button\b(?=[^>]*data-bs-toggle=""offcanvas"")(?=[^>]*data-bs-target=""#app-navigation"")(?=[^>]*aria-controls=""app-navigation"")(?=[^>]*aria-label="")[^>]*>", html);
        Match sidebar = Regex.Match(html, @"<aside\b(?=[^>]*id=""app-navigation"")[^>]*>[\s\S]*?</aside>");
        Assert.True(sidebar.Success);
        Assert.Contains("offcanvas-lg", sidebar.Value, StringComparison.Ordinal);
        Assert.Contains("data-bs-dismiss=\"offcanvas\"", sidebar.Value, StringComparison.Ordinal);
        Assert.Contains("aria-labelledby=\"app-navigation-title\"", sidebar.Value, StringComparison.Ordinal);
        Assert.Contains("id=\"app-navigation-title\"", sidebar.Value, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Основна навігація\"", sidebar.Value, StringComparison.Ordinal);
        Assert.Matches(@"<a\b(?=[^>]*href=""/Secretary/Diplomas"")(?=[^>]*aria-current=""page"")[^>]*>", sidebar.Value);
        Assert.DoesNotContain("/Student/Diploma", sidebar.Value, StringComparison.Ordinal);
        Assert.Contains("href=\"#main-content\"", html, StringComparison.Ordinal);
        Assert.Matches(@"<form\b(?=[^>]*action=""/Account/Logout"")(?=[^>]*method=""post"")[^>]*>[\s\S]*?name=""__RequestVerificationToken""[\s\S]*?</form>", html);

        using FormUrlEncodedContent missingToken = new([]);
        using HttpResponseMessage rejected = await client.PostAsync("/Account/Logout", missingToken);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
    }

    [Fact]
    public async Task SuperAdmin_Home_ExposesPreviewThroughProtectedPost()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        Guid adminId = await IntegrationSuperAdminHelper.CreateSuperAdminUserAsync(provider);
        await using DiplomaManagementSystemWebApplicationFactory factory = CreateVerifiedFactory();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, adminId);

        using HttpResponseMessage landing = await client.GetAsync("/Home/Modules");
        Assert.Equal(HttpStatusCode.Redirect, landing.StatusCode);
        Assert.Matches(@"^/SuperAdmin(?:/Home(?:/Index)?)?$", landing.Headers.Location?.ToString() ?? string.Empty);
        string html = await GetHtmlAsync(client, landing.Headers.Location!.ToString());
        Assert.DoesNotContain("module-chooser", html, StringComparison.Ordinal);
        Match adminForm = Assert.Single(Regex.Matches(html, @"<form\b[^>]*>[\s\S]*?</form>").Cast<Match>(),
            match => match.Value.Contains("value=\"Admin\"", StringComparison.Ordinal));
        Assert.Contains("action=\"/AdminPreview/Set\"", adminForm.Value, StringComparison.Ordinal);
        Assert.Contains("method=\"post\"", adminForm.Value, StringComparison.Ordinal);
        Assert.Contains("name=\"__RequestVerificationToken\"", adminForm.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/Student/Diploma\"", html, StringComparison.Ordinal);

        using FormUrlEncodedContent missingToken = new(new Dictionary<string, string> { ["mode"] = "Admin" });
        using HttpResponseMessage rejected = await client.PostAsync("/AdminPreview/Set", missingToken);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["mode"] = "Admin",
            ["__RequestVerificationToken"] = AntiforgeryTokenParser.Parse(html),
        });
        using HttpResponseMessage accepted = await client.PostAsync("/AdminPreview/Set", form);
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        Assert.Matches(@"^/Admin(?:/Home(?:/Index)?)?$", accepted.Headers.Location?.ToString() ?? string.Empty);
    }

    private DiplomaManagementSystemWebApplicationFactory CreateVerifiedFactory()
    {
        DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        return factory;
    }

    private static async Task<string> GetHtmlAsync(HttpClient client, string path)
    {
        using HttpResponseMessage response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    private static void AssertChooser(string html)
    {
        Assert.Contains("module-chooser", html, StringComparison.Ordinal);
        Assert.Contains("module-card", html, StringComparison.Ordinal);
    }
}
