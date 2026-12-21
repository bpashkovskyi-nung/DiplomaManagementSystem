using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Integration.Tests.Support;
using DiplomaManagementSystem.Integration.Tests.Web;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class DocumentDownloadScenarioTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task UploadStudentWork_ExposesDocumentIdInsteadOfStoragePath()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        Assert.IsType<IntegrationTestEmailSender>(services.GetRequiredService<DiplomaManagementSystem.Application.Notifications.Contracts.IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await WorkflowScenarioRunner.RunUpToReviewerAssignedAsync(services, scenario);
        await WorkflowScenarioRunner.UploadStudentWorkAsync(services, scenario);
        IDiplomaDocumentService documentService = services.GetRequiredService<IDiplomaDocumentService>();
        DiplomaDocumentDto document = Assert.Single(
            (await documentService.GetDocumentsAsync(scenario.DiplomaId, CancellationToken.None)).StudentWorkVersions);
        Assert.Equal($"/diploma-documents/{document.Id}/download", document.ViewUrl);
        Assert.True(document.SizeBytes > 0);
    }
}
