using System.Net;

using DiplomaManagementSystem.Application.Student.Contracts;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class SupervisorWorkflowEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task PostSubmitTopic_ValidatesAndSubmitsTopicAsSupervisor()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        ServiceProvider provider = fixture.CreateProvider();
        try
        {
            IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
            await using (AsyncServiceScope setupScope = provider.CreateAsyncScope())
            {
                IServiceProvider services = setupScope.ServiceProvider;
                IStudentDiplomaService studentService = services.GetRequiredService<IStudentDiplomaService>();
                await studentService.SelectSupervisorAsync(
                    scenario.StudentId,
                    new SelectSupervisorDto(scenario.DiplomaId, scenario.SupervisorId),
                    CancellationToken.None);
                await services.GetRequiredService<DiplomaManagementSystem.Application.Employee.Contracts.ISupervisorWorkflowService>()
                    .ConfirmStudentAsync(scenario.SupervisorId, scenario.DiplomaId, CancellationToken.None);
            }

            await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
            HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SupervisorId);
            HttpResponseMessage detailsResponse = await client.GetAsync($"/Employee/Supervisor/Details?id={scenario.DiplomaId}");
            detailsResponse.EnsureSuccessStatusCode();
            string token = AntiforgeryTokenParser.Parse(await detailsResponse.Content.ReadAsStringAsync());

            FormUrlEncodedContent invalidForm = new(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["DiplomaId"] = scenario.DiplomaId.ToString(),
                ["Title"] = " ",
            });
            HttpResponseMessage invalidResponse = await client.PostAsync("/Employee/Supervisor/SubmitTopic", invalidForm);
            Assert.Equal(HttpStatusCode.Redirect, invalidResponse.StatusCode);
            Assert.Contains("/Employee/Supervisor/Details", invalidResponse.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);

            HttpResponseMessage refreshedDetails = await client.GetAsync($"/Employee/Supervisor/Details?id={scenario.DiplomaId}");
            string freshToken = AntiforgeryTokenParser.Parse(await refreshedDetails.Content.ReadAsStringAsync());
            FormUrlEncodedContent validForm = new(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = freshToken,
                ["DiplomaId"] = scenario.DiplomaId.ToString(),
                ["Title"] = "Тема керівника",
            });
            HttpResponseMessage validResponse = await client.PostAsync("/Employee/Supervisor/SubmitTopic", validForm);
            Assert.Equal(HttpStatusCode.Redirect, validResponse.StatusCode);

            await using AsyncServiceScope verifyScope = factory.Services.CreateAsyncScope();
            MyDiplomaDto diploma = await verifyScope.ServiceProvider.GetRequiredService<IStudentDiplomaService>()
                .GetMyDiplomaAsync(scenario.StudentId, CancellationToken.None);
            Assert.Contains(diploma.History.TopicVersions, version =>
                version.Title == "Тема керівника" && version.Status == TopicVersionStatus.PendingHead);
        }
        finally
        {
            await provider.DisposeAsync();
        }
    }

    [Fact]
    public async Task PostConfirm_RedirectsAndConfirmsStudent()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        HttpClient studentClient = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);

        HttpResponseMessage studentPage = await studentClient.GetAsync("/Student/Diploma");
        studentPage.EnsureSuccessStatusCode();
        string studentHtml = await studentPage.Content.ReadAsStringAsync();
        string studentToken = AntiforgeryTokenParser.Parse(studentHtml);

        FormUrlEncodedContent selectForm = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = studentToken,
            ["DiplomaId"] = scenario.DiplomaId.ToString(),
            ["SupervisorId"] = scenario.SupervisorId.ToString(),
        });
        await studentClient.PostAsync("/Student/Diploma/SelectSupervisor", selectForm);

        HttpClient supervisorClient = IntegrationTestWebClient.CreateClient(factory, scenario.SupervisorId);
        HttpResponseMessage pendingPage = await supervisorClient.GetAsync("/Employee/Supervisor/PendingStudents");
        pendingPage.EnsureSuccessStatusCode();
        string html = await pendingPage.Content.ReadAsStringAsync();
        string token = AntiforgeryTokenParser.Parse(html);

        FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["diplomaId"] = scenario.DiplomaId.ToString(),
        });

        HttpResponseMessage postResponse = await supervisorClient.PostAsync("/Employee/Supervisor/Confirm", form);

        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);
        Assert.Contains(
            "/Employee/Supervisor/PendingStudents",
            postResponse.Headers.Location?.ToString(),
            StringComparison.OrdinalIgnoreCase);

        await using AsyncServiceScope verifyScope = factory.Services.CreateAsyncScope();
        IStudentDiplomaService studentService = verifyScope.ServiceProvider.GetRequiredService<IStudentDiplomaService>();
        MyDiplomaDto diploma = await studentService.GetMyDiplomaAsync(scenario.StudentId, CancellationToken.None);

        Assert.Equal(SupervisorAssignmentStatus.Confirmed, diploma.Assignments.SupervisorAssignmentStatus);
    }

    [Fact]
    public async Task PostApproveTopic_RedirectsAndApprovesTopic()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope setupScope = fixture.CreateProvider().CreateAsyncScope();
        await WorkflowScenarioRunner.RunUpToTopicSubmittedAsync(setupScope.ServiceProvider, scenario);
        Guid versionId = await WorkflowScenarioRunner.GetPendingTopicVersionIdAsync(
            setupScope.ServiceProvider,
            scenario.StudentId);

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.SupervisorId);

        HttpResponseMessage pageResponse = await client.GetAsync("/Employee/Supervisor/TopicReviews");
        pageResponse.EnsureSuccessStatusCode();
        string html = await pageResponse.Content.ReadAsStringAsync();
        string token = AntiforgeryTokenParser.Parse(html);

        FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["VersionId"] = versionId.ToString(),
        });

        HttpResponseMessage postResponse = await client.PostAsync("/Employee/Supervisor/ApproveTopic", form);

        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);
        Assert.Contains(
            "/Employee/Supervisor/TopicReviews",
            postResponse.Headers.Location?.ToString(),
            StringComparison.OrdinalIgnoreCase);

        await using AsyncServiceScope verifyScope = factory.Services.CreateAsyncScope();
        IStudentDiplomaService studentService = verifyScope.ServiceProvider.GetRequiredService<IStudentDiplomaService>();
        MyDiplomaDto diploma = await studentService.GetMyDiplomaAsync(scenario.StudentId, CancellationToken.None);

        Assert.Equal(TopicVersionStatus.PendingHead, diploma.History.TopicVersions.Single(v => v.VersionId == versionId).Status);
    }
}
