using System.Net;
using System.Text.RegularExpressions;

using DiplomaManagementSystem.Application.Admin.AnnualRoles.Contracts;
using DiplomaManagementSystem.Application.Admin.AnnualRoles.Dtos;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class TodoUiActionsEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task AdminHome_ShowsCreateActionInHeadingAndOpensForm()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        Guid adminId = await IntegrationAdminHelper.CreateAdminUserAsync(provider);
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, adminId);

        string html = WebUtility.HtmlDecode(await client.GetStringAsync("/Admin/Home", TestContext.Current.CancellationToken));
        Match heading = Regex.Match(html, @"<div\b[^>]*ux-page-heading[^>]*>[\s\S]*?</div>");
        Assert.True(heading.Success);
        Assert.Contains("Сесії захисту", heading.Value, StringComparison.Ordinal);
        Assert.Contains("/Admin/DefenceSessions/Create", heading.Value, StringComparison.Ordinal);
        Match sidebar = Regex.Match(html, @"<aside\b[^>]*id=""app-navigation""[\s\S]*?</aside>");
        Assert.True(sidebar.Success);
        Assert.DoesNotContain("/Admin/DefenceSessions/Create", sidebar.Value, StringComparison.Ordinal);
        string form = WebUtility.HtmlDecode(await client.GetStringAsync("/Admin/DefenceSessions/Create", TestContext.Current.CancellationToken));
        Assert.Contains("Нова сесія захисту", form, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/Secretary/SessionSetup/Index")]
    [InlineData("/Secretary/DefenceDates/Index")]
    [InlineData("/Secretary/Documents/TopicOrder")]
    [InlineData("/Secretary/Reports/Admitted")]
    public async Task SecretaryPage_SelectedSession_DoesNotRepeatSelectorLabel(string path)
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SecretaryId);
        IntegrationTestWebClient.SetSecretarySessionCookie(client, scenario.SessionId);

        string html = WebUtility.HtmlDecode(await client.GetStringAsync(path, TestContext.Current.CancellationToken));
        Match selected = Regex.Match(html, $@"<option\b(?=[^>]*value=""{scenario.SessionId}"")(?=[^>]*selected)[^>]*>([^<]+)</option>", RegexOptions.IgnoreCase);
        if (selected.Success)
        {
            string label = selected.Groups[1].Value.Trim();
            Assert.False(string.IsNullOrWhiteSpace(label));
            Assert.DoesNotMatch(@"<p\b[^>]*>\s*" + Regex.Escape(label) + @"\s*</p>", html);
        }
        else
        {
            MatchCollection labels = Regex.Matches(html, @"<p\b[^>]*class=""[^""]*text-muted small mb-3[^""]*""[^>]*>\s*([^<]+)\s*</p>");
            Match label = Assert.Single(labels.Cast<Match>());
            Assert.False(string.IsNullOrWhiteSpace(label.Groups[1].Value));
            Assert.DoesNotMatch(@"<p\b[^>]*>\s*" + Regex.Escape(label.Groups[1].Value.Trim()) + @"\s*</p>\s*<p\b[^>]*>\s*" + Regex.Escape(label.Groups[1].Value.Trim()) + @"\s*</p>", html);
        }
        Assert.Contains("app-navigation", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AntiPlagiarismPending_AuthorizedReviewer_SeesPairedDecisionActions()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await WorkflowScenarioRunner.RunUpToAntiPlagiarismStepAsync(scope.ServiceProvider, scenario, TestContext.Current.CancellationToken);
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.AntiPlagiarismId);

        string html = WebUtility.HtmlDecode(await client.GetStringAsync("/Employee/AntiPlagiarism/Pending", TestContext.Current.CancellationToken));
        Match pair = Regex.Match(html, @"<div\b[^>]*class=""[^""]*flex-row[^""]*flex-wrap[^""]*""[^>]*>[\s\S]*?</div>");
        Assert.True(pair.Success);
        Assert.Contains(@"data-checkpoint-outcome=""Approved""", pair.Value, StringComparison.Ordinal);
        Assert.Contains(@"data-checkpoint-outcome=""NotApproved""", pair.Value, StringComparison.Ordinal);
        Assert.Contains("data-bs-target=", pair.Value, StringComparison.Ordinal);
        Assert.Contains("flex-lg-nowrap", pair.Value, StringComparison.Ordinal);
        Assert.Contains("data-checkpoint-review-modal", html, StringComparison.Ordinal);
    }
    [Fact]
    public async Task SecretaryPage_MultipleSessions_PreservesSelectedSessionWithoutDuplicateLabel()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        await IntegrationDepartmentHelper.EnsureDefaultDepartmentContextAsync(services);
        Guid second = await services.GetRequiredService<IDefenceSessionService>().CreateAsync(new DefenceSessionFormDto(null, 2025, DefenceSessionType.Master, 2), TestContext.Current.CancellationToken);
        await services.GetRequiredService<IAnnualRoleService>().AssignAsync(new AssignAnnualRoleDto(second, AnnualRoleType.ExamCommissionSecretary, scenario.SecretaryId), TestContext.Current.CancellationToken);
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SecretaryId);
        IntegrationTestWebClient.SetSecretarySessionCookie(client, second);

        string html = WebUtility.HtmlDecode(await client.GetStringAsync("/Secretary/SessionSetup/Index", TestContext.Current.CancellationToken));
        Match selected = Regex.Match(html, $@"<option\b(?=[^>]*value=""{second}"")(?=[^>]*selected)[^>]*>([^<]+)</option>", RegexOptions.IgnoreCase);
        Assert.True(selected.Success);
        Assert.Contains(scenario.SessionId.ToString(), html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(@"<p\b[^>]*>\s*" + Regex.Escape(selected.Groups[1].Value.Trim()) + @"\s*</p>", html);
    }

    [Fact]
    public async Task AntiPlagiarismPending_Student_RedirectsToAccessDenied()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);

        using HttpResponseMessage response = await client.GetAsync("/Employee/AntiPlagiarism/Pending", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/AccessDenied", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
