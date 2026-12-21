using System.Net;

using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class DocumentDownloadPreviewTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Download_Preview_UsesSelectedUserPermissions()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        Guid admin = await IntegrationSuperAdminHelper.CreateSuperAdminUserAsync(provider);
        Guid department = await IntegrationDepartmentHelper.GetDefaultDepartmentIdAsync(provider);
        Guid faculty = await IntegrationDepartmentHelper.GetDefaultFacultyIdAsync(provider);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await WorkflowScenarioRunner.RunUpToSupervisorFeedbackStepAsync(scope.ServiceProvider, scenario);
        IDiplomaDocumentService documents = scope.ServiceProvider.GetRequiredService<IDiplomaDocumentService>();
        DiplomaDocumentDto document = Assert.Single(
            (await documents.GetDocumentsAsync(scenario.DiplomaId)).StudentWorkVersions);

        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, admin);
        string enterToken = AntiforgeryTokenParser.Parse(await client.GetStringAsync($"/SuperAdmin/Departments?facultyId={faculty}"));
        using HttpResponseMessage enter = await client.PostAsync("/SuperAdmin/Departments/Enter", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = enterToken, ["id"] = department.ToString() }));
        Assert.Equal(HttpStatusCode.Redirect, enter.StatusCode);

        string token = AntiforgeryTokenParser.Parse(await client.GetStringAsync("/SuperAdmin/Home/Index"));
        using HttpResponseMessage set = await client.PostAsync("/AdminPreview/Set", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["mode"] = "Employee", ["returnUrl"] = "/" }));
        Assert.Equal(HttpStatusCode.Redirect, set.StatusCode);

        using HttpResponseMessage unselected = await client.GetAsync(document.ViewUrl);
        Assert.False(unselected.IsSuccessStatusCode);
        Assert.DoesNotContain("test document content", await unselected.Content.ReadAsStringAsync());

        foreach ((Guid user, bool allowed) in new[] { (scenario.HeadId, false), (scenario.SupervisorId, true) })
        {
            string selection = await client.GetStringAsync("/AdminPreview/SelectUser?mode=Employee");
            string selectToken = AntiforgeryTokenParser.Parse(selection);
            using HttpResponseMessage selected = await client.PostAsync("/AdminPreview/SetUser", new FormUrlEncodedContent(
                new Dictionary<string, string> { ["__RequestVerificationToken"] = selectToken, ["userId"] = user.ToString(), ["returnUrl"] = "/" }));
            Assert.Equal(HttpStatusCode.Redirect, selected.StatusCode);
            using HttpResponseMessage response = await client.GetAsync(document.ViewUrl);
            Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.NotFound, response.StatusCode);
            if (!allowed)
            {
                Assert.DoesNotContain("test document content", await response.Content.ReadAsStringAsync());
            }
        }

        using HttpClient studentClient = IntegrationTestWebClient.CreateClient(factory, admin);
        string studentEnterToken = AntiforgeryTokenParser.Parse(await studentClient.GetStringAsync($"/SuperAdmin/Departments?facultyId={faculty}"));
        using HttpResponseMessage studentEnter = await studentClient.PostAsync("/SuperAdmin/Departments/Enter", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = studentEnterToken, ["id"] = department.ToString() }));
        Assert.Equal(HttpStatusCode.Redirect, studentEnter.StatusCode);
        token = AntiforgeryTokenParser.Parse(await studentClient.GetStringAsync("/SuperAdmin/Home/Index"));
        using HttpResponseMessage studentMode = await studentClient.PostAsync("/AdminPreview/Set", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["mode"] = "Student", ["returnUrl"] = "/" }));
        Assert.Equal(HttpStatusCode.Redirect, studentMode.StatusCode);
        string studentSelection = await studentClient.GetStringAsync("/AdminPreview/SelectUser?mode=Student");
        using HttpResponseMessage student = await studentClient.PostAsync("/AdminPreview/SetUser", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = AntiforgeryTokenParser.Parse(studentSelection),
                ["userId"] = scenario.StudentId.ToString(),
                ["returnUrl"] = "/",
            }));
        Assert.Equal(HttpStatusCode.Redirect, student.StatusCode);
        using HttpResponseMessage denied = await studentClient.GetAsync(document.ViewUrl);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.DoesNotContain("test document content", await denied.Content.ReadAsStringAsync());
    }
}
