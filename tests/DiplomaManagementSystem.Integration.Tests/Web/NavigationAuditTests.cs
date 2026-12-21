using System.Net;
using System.Text.RegularExpressions;

using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class NavigationAuditTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Privacy_Anonymous_HasUkrainianPageTitle()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory);
        string html = WebUtility.HtmlDecode(await client.GetStringAsync("/Home/Privacy"));
        Assert.Contains("<title>Конфіденційність - Система випускових робіт</title>", html, StringComparison.Ordinal);
        Assert.Contains("<h1>Конфіденційність</h1>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "FormattingReview", "file-check")]
    [InlineData(false, "AntiPlagiarism", "shield-check")]
    public async Task Pending_Reviewer_ShowsControllerIconAndCount(bool formatting, string controller, string icon)
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        if (formatting)
        {
            await WorkflowScenarioRunner.RunUpToFormattingReviewStepAsync(scope.ServiceProvider, scenario);
        }
        else
        {
            await WorkflowScenarioRunner.RunUpToAntiPlagiarismStepAsync(scope.ServiceProvider, scenario);
        }

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, formatting ? scenario.FormattingId : scenario.AntiPlagiarismId);
        string html = WebUtility.HtmlDecode(await client.GetStringAsync($"/Employee/{controller}/Pending"));
        Match link = Regex.Match(html, $@"<a\b[^>]*href=""/Employee/{controller}/Pending""[^>]*>[\s\S]*?</a>");
        Assert.True(link.Success);
        Assert.Contains($"bi-{icon}", link.Value, StringComparison.Ordinal);
        Assert.Matches(@"<span class=""badge bg-primary"">1</span>", link.Value);
        Assert.Matches(@"<title>[^<]+ - Система випускових робіт</title>", html);
    }

    [Fact]
    public async Task AdminSession_Navigation_HasDistinctIconsAndOneHome()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        Guid admin = await IntegrationAdminHelper.CreateAdminUserAsync(provider);
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, admin);
        string html = WebUtility.HtmlDecode(await client.GetStringAsync($"/Admin/DefenceSessions/Details/{scenario.SessionId}"));
        Match sidebar = Regex.Match(html, @"<aside\b[^>]*id=""app-navigation""[\s\S]*?</aside>");
        Assert.True(sidebar.Success);
        foreach ((string controller, string icon) in new[] { ("Employees", "people-fill"), ("Specialties", "journal-bookmark") })
        {
            Match link = Regex.Match(sidebar.Value, $@"<a\b[^>]*href=""/Admin/{controller}""[^>]*>[\s\S]*?</a>");
            Assert.True(link.Success);
            Assert.Contains($"bi-{icon}", link.Value, StringComparison.Ordinal);
        }
        Assert.Single(Regex.Matches(sidebar.Value, @"href=""/Admin(?:/Home(?:/Index)?)?""").Cast<Match>());
        Assert.Contains($"/Admin/Students?defenceSessionId={scenario.SessionId}", sidebar.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EmployeeWithoutPendingWork_ShowsZeroBadge()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.FormattingId);
        string html = WebUtility.HtmlDecode(await client.GetStringAsync("/Employee/FormattingReview/Pending"));
        Match link = Regex.Match(html, @"<a\b[^>]*href=""/Employee/FormattingReview/Pending""[^>]*>[\s\S]*?</a>");
        Assert.True(link.Success);
        Assert.Matches(@"<span class=""badge bg-secondary"">0</span>", link.Value);
    }

    [Fact]
    public async Task RolePages_Navigation_UsesRoleSpecificLinks()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        Guid admin = await IntegrationSuperAdminHelper.CreateSuperAdminUserAsync(provider);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await WorkflowScenarioRunner.RunUpToSupervisorFeedbackStepAsync(scope.ServiceProvider, scenario);
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());

        foreach ((Guid user, string page, string link) in new[]
        {
            (scenario.StudentId, "/Student/Diploma", "/Student/Diploma"),
            (scenario.SecretaryId, "/Secretary/Diplomas", "/Secretary/Diplomas"),
            (admin, "/SuperAdmin/Home/Index", "/SuperAdmin"),
            (scenario.SupervisorId, "/Employee/Supervisor/Students", "/Employee/Supervisor/Students"),
            (scenario.HeadId, "/Employee/DepartmentHead/PendingTopics", "/Employee/DepartmentHead/PendingTopics"),
            (scenario.ReviewerId, "/Employee/Reviewer/Students", "/Employee/Reviewer/Students"),
        })
        {
            using HttpClient client = IntegrationTestWebClient.CreateClient(factory, user);
            if (user == scenario.SecretaryId)
            {
                IntegrationTestWebClient.SetSecretarySessionCookie(client, scenario.SessionId);
            }
            string html = WebUtility.HtmlDecode(await client.GetStringAsync(page));
            Match sidebar = Regex.Match(html, @"<aside\b[^>]*id=""app-navigation""[\s\S]*?</aside>");
            Assert.True(sidebar.Success, page);
            Assert.Contains(link, sidebar.Value, StringComparison.Ordinal);
            string? expectedIcon = user == scenario.SupervisorId ? "person-lines-fill"
                : user == scenario.HeadId ? "people"
                : user == scenario.ReviewerId ? "clipboard-check" : null;
            if (expectedIcon is not null)
            {
                Match anchor = Regex.Match(sidebar.Value, $@"<a\b[^>]*href=""{Regex.Escape(link)}""[^>]*>[\s\S]*?</a>");
                Assert.True(anchor.Success);
                Assert.Contains($"bi-{expectedIcon}", anchor.Value, StringComparison.Ordinal);
            }
            Assert.Matches(@"<title>[^<]+ - [^<]+</title>", html);
        }
    }
}
