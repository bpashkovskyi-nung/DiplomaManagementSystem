using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Student.Contracts;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Integration.Tests.Support;
using DiplomaManagementSystem.Integration.Tests.Web;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class StudentDataIsolationScenarioTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task SubmitTopic_ForeignStudent_CannotChangeAnotherDiploma()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario owner = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        IntegrationScenario other = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IStudentDiplomaService students = scope.ServiceProvider.GetRequiredService<IStudentDiplomaService>();
            await students.SelectSupervisorAsync(owner.StudentId, new SelectSupervisorDto(owner.DiplomaId, owner.SupervisorId));
            await scope.ServiceProvider.GetRequiredService<DiplomaManagementSystem.Application.Employee.Contracts.ISupervisorWorkflowService>()
                .ConfirmStudentAsync(owner.SupervisorId, owner.DiplomaId);
            DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
                students.SubmitTopicAsync(other.StudentId, new SubmitTopicDto(owner.DiplomaId, "Foreign topic")));
            Assert.Equal("Diploma not found.", error.Message);
        }

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IStudentDiplomaService students = scope.ServiceProvider.GetRequiredService<IStudentDiplomaService>();
            Assert.Empty((await students.GetMyDiplomaAsync(owner.StudentId)).History.TopicVersions);
            await students.SubmitTopicAsync(owner.StudentId, new SubmitTopicDto(owner.DiplomaId, "Owner topic"));
        }

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IStudentDiplomaService students = scope.ServiceProvider.GetRequiredService<IStudentDiplomaService>();
            ITopicVersionQueries topics = scope.ServiceProvider.GetRequiredService<ITopicVersionQueries>();
            Assert.Equal("Owner topic", (await topics.GetLatestAsync(owner.DiplomaId))?.Title);
            Assert.Empty((await students.GetMyDiplomaAsync(other.StudentId)).History.TopicVersions);
        }
    }

    [Fact]
    public async Task UploadWork_ForeignStudent_DoesNotPersistDocument()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario owner = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        IntegrationScenario other = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider services = scope.ServiceProvider;
            await WorkflowScenarioRunner.RunUpToReviewerAssignedAsync(services, owner);
            IDiplomaDocumentService documents = services.GetRequiredService<IDiplomaDocumentService>();
            DomainException error = await Assert.ThrowsAsync<DomainException>(() => documents.UploadStudentWorkAsync(
                other.StudentId, owner.DiplomaId, IntegrationTestDocuments.CreatePdf("foreign.pdf")));
            Assert.Equal("Diploma not found.", error.Message);
        }

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IDiplomaDocumentService documents = scope.ServiceProvider.GetRequiredService<IDiplomaDocumentService>();
            Assert.Empty((await documents.GetDocumentsAsync(owner.DiplomaId)).StudentWorkVersions);
            await documents.UploadStudentWorkAsync(owner.StudentId, owner.DiplomaId, IntegrationTestDocuments.CreatePdf("owner.pdf"));
        }

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IDiplomaDocumentService documents = scope.ServiceProvider.GetRequiredService<IDiplomaDocumentService>();
            Assert.Single((await documents.GetDocumentsAsync(owner.DiplomaId)).StudentWorkVersions);
            Assert.Empty((await documents.GetDocumentsAsync(other.DiplomaId)).StudentWorkVersions);
        }
    }
}
