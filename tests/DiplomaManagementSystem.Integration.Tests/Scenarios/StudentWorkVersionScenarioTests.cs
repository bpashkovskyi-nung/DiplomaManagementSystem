using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Student.Contracts;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Integration.Tests.Support;
using DiplomaManagementSystem.Integration.Tests.Web;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class StudentWorkVersionScenarioTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task UploadStudentWork_VersionsAndArchive_PreservesExistingVersions()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using var factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        await WorkflowScenarioRunner.RunUpToReviewerAssignedAsync(services, scenario);
        IDiplomaDocumentService documents = services.GetRequiredService<IDiplomaDocumentService>();
        await documents.UploadStudentWorkAsync(scenario.StudentId, scenario.DiplomaId, IntegrationTestDocuments.CreatePdf("first.pdf"));
        await documents.UploadStudentWorkAsync(scenario.StudentId, scenario.DiplomaId, IntegrationTestDocuments.CreatePdf("second.pdf"));
        Assert.Equal(2, (await documents.GetDocumentsAsync(scenario.DiplomaId)).StudentWorkVersions.Count);
        await services.GetRequiredService<IDefenceSessionService>().ArchiveAsync(scenario.SessionId, scenario.SecretaryId);
        await Assert.ThrowsAsync<DomainException>(() => services.GetRequiredService<IStudentDiplomaService>()
            .UploadWorkAsync(scenario.StudentId, scenario.DiplomaId, IntegrationTestDocuments.CreatePdf("archived.pdf")));
        await using AsyncServiceScope read = provider.CreateAsyncScope();
        var versions = (await read.ServiceProvider.GetRequiredService<IDiplomaDocumentService>()
            .GetDocumentsAsync(scenario.DiplomaId)).StudentWorkVersions;
        Assert.Equal(2, versions.Count);
    }
}
