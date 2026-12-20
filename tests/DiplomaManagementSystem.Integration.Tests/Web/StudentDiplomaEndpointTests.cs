using System.Net;
using System.Net.Http.Headers;

using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Student.Contracts;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class StudentDiplomaEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task GetAndPostSubmitTopic_WhenSupervisorConfirmed_ValidatesThenSubmitsTopic()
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
                await services.GetRequiredService<ISupervisorWorkflowService>().ConfirmStudentAsync(
                    scenario.SupervisorId,
                    scenario.DiplomaId,
                    CancellationToken.None);
            }

            await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
            HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);

            HttpResponseMessage formResponse = await client.GetAsync("/Student/Diploma/SubmitTopic");
            Assert.Equal(HttpStatusCode.OK, formResponse.StatusCode);
            string html = await formResponse.Content.ReadAsStringAsync();
            string token = AntiforgeryTokenParser.Parse(html);

            FormUrlEncodedContent invalidForm = new(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["DiplomaId"] = scenario.DiplomaId.ToString(),
                ["Title"] = " ",
            });
            HttpResponseMessage invalidResponse = await client.PostAsync("/Student/Diploma/SubmitTopic", invalidForm);
            Assert.Equal(HttpStatusCode.OK, invalidResponse.StatusCode);
            string invalidHtml = await invalidResponse.Content.ReadAsStringAsync();
            Assert.Contains("field-validation-error", invalidHtml, StringComparison.OrdinalIgnoreCase);

            HttpResponseMessage freshFormResponse = await client.GetAsync("/Student/Diploma/SubmitTopic");
            string freshToken = AntiforgeryTokenParser.Parse(await freshFormResponse.Content.ReadAsStringAsync());
            FormUrlEncodedContent validForm = new(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = freshToken,
                ["DiplomaId"] = scenario.DiplomaId.ToString(),
                ["Title"] = "Комп'ютерні мережі",
            });
            HttpResponseMessage validResponse = await client.PostAsync("/Student/Diploma/SubmitTopic", validForm);

            Assert.Equal(HttpStatusCode.Redirect, validResponse.StatusCode);
            Assert.Contains("/Student/Diploma", validResponse.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
            await using AsyncServiceScope verifyScope = factory.Services.CreateAsyncScope();
            MyDiplomaDto diploma = await verifyScope.ServiceProvider
                .GetRequiredService<IStudentDiplomaService>()
                .GetMyDiplomaAsync(scenario.StudentId, CancellationToken.None);
            Assert.Contains(diploma.History.TopicVersions, version =>
                version.Title == "Комп'ютерні мережі" && version.Status == TopicVersionStatus.PendingSupervisor);
        }
        finally
        {
            await provider.DisposeAsync();
        }
    }

    [Fact]
    public async Task PostUploadWork_RedirectsAndStoresDocument()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope setupScope = fixture.CreateProvider().CreateAsyncScope();
        await WorkflowScenarioRunner.RunUpToReviewerAssignedAsync(setupScope.ServiceProvider, scenario);

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);

        HttpResponseMessage indexResponse = await client.GetAsync("/Student/Diploma");
        indexResponse.EnsureSuccessStatusCode();
        string html = await indexResponse.Content.ReadAsStringAsync();
        string token = AntiforgeryTokenParser.Parse(html);

        byte[] documentBytes = "test document content"u8.ToArray();
        MultipartFormDataContent form = new();
        form.Add(new StringContent(token), "__RequestVerificationToken");
        form.Add(new StringContent(scenario.DiplomaId.ToString()), "DiplomaId");
        ByteArrayContent fileContent = new(documentBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(fileContent, "WorkFile", "student-work.pdf");

        HttpResponseMessage postResponse = await client.PostAsync("/Student/Diploma/UploadWork", form);

        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);
        Assert.Contains("/Student/Diploma", postResponse.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);

        await using AsyncServiceScope verifyScope = factory.Services.CreateAsyncScope();
        IDiplomaDocumentService documentService = verifyScope.ServiceProvider.GetRequiredService<IDiplomaDocumentService>();
        IStudentDiplomaService studentService = verifyScope.ServiceProvider.GetRequiredService<IStudentDiplomaService>();
        DiplomaDocumentsBundleDto bundle = await documentService.GetDocumentsAsync(scenario.DiplomaId, CancellationToken.None);
        MyDiplomaDto diploma = await studentService.GetMyDiplomaAsync(scenario.StudentId, CancellationToken.None);

        Assert.Single(bundle.StudentWorkVersions);
        Assert.Equal(DiplomaLifecycleStatus.WorkInProgressByStudent, diploma.State!.LifecycleStatus);
        Assert.Null(diploma.State.CurrentAdmissionStep);

        HttpResponseMessage refreshedIndexResponse = await client.GetAsync("/Student/Diploma");
        refreshedIndexResponse.EnsureSuccessStatusCode();
        string refreshedHtml = await refreshedIndexResponse.Content.ReadAsStringAsync();
        string decodedHtml = WebUtility.HtmlDecode(refreshedHtml);

        Assert.Equal(1, refreshedHtml.Split("workflow-progress-card", StringSplitOptions.None).Length - 1);
        Assert.Contains("Хід роботи", decodedHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Прогрес підготовки", decodedHtml, StringComparison.Ordinal);
        Assert.Contains(
            "<details class=\"workflow-progress-history mt-4\" aria-label=\"Історія подій\">",
            refreshedHtml,
            StringComparison.Ordinal);
        Assert.Contains("<summary class=\"workflow-progress-history__summary\">", refreshedHtml, StringComparison.Ordinal);
        Assert.Matches("<span class=\"workflow-progress-history__count\">[0-9]+</span>", refreshedHtml);
        Assert.Contains("<ol class=\"student-timeline\">", refreshedHtml, StringComparison.Ordinal);
        Assert.Contains("workflow-step--upcoming", refreshedHtml, StringComparison.Ordinal);
        Assert.Contains("Очікується", decodedHtml, StringComparison.Ordinal);
        Assert.Contains("student-timeline__file", refreshedHtml, StringComparison.Ordinal);
        Assert.Contains(bundle.StudentWorkVersions.Single().FileName, decodedHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PostDeclareWorkReady_RedirectsAndStartsAdmissionReview()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope setupScope = fixture.CreateProvider().CreateAsyncScope();
        await WorkflowScenarioRunner.RunUpToReviewerAssignedAsync(setupScope.ServiceProvider, scenario);
        await WorkflowScenarioRunner.UploadStudentWorkAsync(setupScope.ServiceProvider, scenario);

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        HttpClient client = IntegrationTestWebClient.CreateClient(factory, scenario.StudentId);

        HttpResponseMessage indexResponse = await client.GetAsync("/Student/Diploma");
        indexResponse.EnsureSuccessStatusCode();
        string token = AntiforgeryTokenParser.Parse(await indexResponse.Content.ReadAsStringAsync());

        FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
        });

        HttpResponseMessage postResponse = await client.PostAsync("/Student/Diploma/DeclareWorkReady", form);

        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);
        Assert.Contains("/Student/Diploma", postResponse.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);

        await using AsyncServiceScope verifyScope = factory.Services.CreateAsyncScope();
        IStudentDiplomaService studentService = verifyScope.ServiceProvider.GetRequiredService<IStudentDiplomaService>();
        MyDiplomaDto diploma = await studentService.GetMyDiplomaAsync(scenario.StudentId, CancellationToken.None);

        Assert.Equal(DiplomaLifecycleStatus.AwaitingSupervisorFeedback, diploma.State!.LifecycleStatus);
        Assert.Equal(AdmissionStep.SupervisorFeedback, diploma.State.CurrentAdmissionStep);
    }
}
