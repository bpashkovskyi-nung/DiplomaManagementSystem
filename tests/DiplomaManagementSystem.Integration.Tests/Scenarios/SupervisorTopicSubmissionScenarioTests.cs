using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Student.Contracts;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class SupervisorTopicSubmissionScenarioTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task SubmitTopicForStudent_SupersedesPendingStudentVersionAndCreatesSupervisorVersion()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        ServiceProvider provider = fixture.CreateProvider();
        try
        {
            IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            await WorkflowScenarioRunner.RunUpToTopicSubmittedAsync(services, scenario);

            ISupervisorWorkflowService supervisorService = services.GetRequiredService<ISupervisorWorkflowService>();
            await supervisorService.SubmitTopicForStudentAsync(
                scenario.SupervisorId,
                new SubmitTopicForStudentDto(scenario.DiplomaId, "  Затверджена керівником тема  "),
                CancellationToken.None);

            IStudentDiplomaService studentService = services.GetRequiredService<IStudentDiplomaService>();
            var diploma = await studentService.GetMyDiplomaAsync(scenario.StudentId, CancellationToken.None);
            Assert.NotNull(diploma);

            Assert.Collection(
                diploma.History.TopicVersions.OrderBy(version => version.VersionNumber),
                prior =>
                {
                    Assert.Equal(1, prior.VersionNumber);
                    Assert.Equal(TopicVersionStatus.Superseded, prior.Status);
                },
                current =>
                {
                    Assert.Equal(2, current.VersionNumber);
                    Assert.Equal("Затверджена керівником тема", current.Title);
                    Assert.Equal(TopicVersionStatus.PendingHead, current.Status);
                    Assert.Equal("Supervisor One", current.SupervisorReviewedByName);
                });
        }
        finally
        {
            await provider.DisposeAsync();
        }
    }
}
