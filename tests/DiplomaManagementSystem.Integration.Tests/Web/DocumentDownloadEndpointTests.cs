using System.Net;

using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Infrastructure.Storage;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class DocumentDownloadEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task GetDownload_AssignedSupervisorAndOtherUsers_EnforcesAuthorization()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await WorkflowScenarioRunner.RunUpToSupervisorFeedbackStepAsync(scope.ServiceProvider, scenario);
        IDiplomaDocumentService documents = scope.ServiceProvider.GetRequiredService<IDiplomaDocumentService>();
        DiplomaDocumentDto document = Assert.Single(
            (await documents.GetDocumentsAsync(scenario.DiplomaId, CancellationToken.None)).StudentWorkVersions);

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        using HttpClient supervisor = IntegrationTestWebClient.CreateClient(factory, scenario.SupervisorId);
        using HttpClient student = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);
        using HttpClient anonymous = IntegrationTestWebClient.CreateClient(factory);

        using HttpResponseMessage allowed = await supervisor.GetAsync(document.ViewUrl);
        allowed.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", allowed.Content.Headers.ContentType?.MediaType);
        byte[] body = await allowed.Content.ReadAsByteArrayAsync();
        Assert.Contains("test document content"u8.ToArray(), body);

        using HttpResponseMessage denied = await student.GetAsync(document.ViewUrl);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.DoesNotContain("test document content", await denied.Content.ReadAsStringAsync());

        using HttpResponseMessage unauthenticated = await anonymous.GetAsync(document.ViewUrl);
        Assert.Equal(HttpStatusCode.Redirect, unauthenticated.StatusCode);
        Assert.Contains("/Account/Login", unauthenticated.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);

        string encodedPath = Uri.EscapeDataString(LocalFilePathCodec.EncodePath(Path.Combine(Path.GetTempPath(), "secret.pdf")));
        using HttpResponseMessage legacy = await supervisor.GetAsync($"/local-files/{encodedPath}");
        Assert.Equal(HttpStatusCode.NotFound, legacy.StatusCode);
        using HttpResponseMessage traversal = await supervisor.GetAsync($"/local-files/{Uri.EscapeDataString("../secret.pdf")}");
        Assert.Equal(HttpStatusCode.NotFound, traversal.StatusCode);
    }
}
