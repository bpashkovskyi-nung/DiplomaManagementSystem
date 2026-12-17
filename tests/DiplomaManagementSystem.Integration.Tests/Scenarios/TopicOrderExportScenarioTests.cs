using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Secretary.Documents.Contracts;
using DiplomaManagementSystem.Application.Secretary.Documents.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Integration.Tests.Support;
using DiplomaManagementSystem.Integration.Tests.Web;

using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class TopicOrderExportScenarioTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task ExportDocx_SelectedGroup_UsesPersistedTopicAndAssignmentsOnlyFromSelectedSession()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario selected = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        IntegrationScenario other = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            await WorkflowScenarioRunner.RunUpToReviewerAssignedAsync(scope.ServiceProvider, selected);
            await WorkflowScenarioRunner.RunUpToReviewerAssignedAsync(scope.ServiceProvider, other);
        }

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            ITopicOrderDocumentService orders = scope.ServiceProvider.GetRequiredService<ITopicOrderDocumentService>();
            TopicOrderFormDto? form = await orders.GetFormAsync(selected.SessionId);
            Assert.NotNull(form);
            Assert.Contains(form.StudyGroups, group => group.Id == selected.GroupId);
            Assert.DoesNotContain(form.StudyGroups, group => group.Id == other.GroupId);
            TopicOrderGenerateRequestDto request = new(selected.SessionId, "42-A", 2026, [selected.GroupId]);
            TopicOrderPreviewDto? preview = await orders.BuildPreviewAsync(request);
            Assert.NotNull(preview);
            TopicOrderStudentRowDto student = Assert.Single(preview.Document.Students);
            Assert.Equal("Тема бакалаврської роботи", student.TopicTitle);
            Assert.False(string.IsNullOrWhiteSpace(student.SupervisorLine));
            Assert.False(string.IsNullOrWhiteSpace(student.ReviewerLine));
            Assert.Equal(1, Assert.Single(preview.Document.Reviewers).AssignmentCount);

            byte[]? bytes = await orders.ExportDocxAsync(request);
            Assert.NotNull(bytes);
            using MemoryStream stream = new(bytes);
            using WordprocessingDocument document = WordprocessingDocument.Open(stream, false);
            Body body = document.MainDocumentPart!.Document!.Body!;
            string text = string.Concat(body.Descendants<Text>().Select(node => node.Text));
            Assert.Contains("42-A", text, StringComparison.Ordinal);
            Assert.Contains(selected.StudyGroupName, text, StringComparison.Ordinal);
            Assert.DoesNotContain(other.StudyGroupName, text, StringComparison.Ordinal);
            Assert.Contains(student.StudentFullName, text, StringComparison.Ordinal);
            Assert.Contains(student.TopicTitle, text, StringComparison.Ordinal);
            Assert.Contains(student.SupervisorLine, text, StringComparison.Ordinal);
            Assert.Contains(student.ReviewerLine, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ExportDocx_GroupFromAnotherSession_RejectsSelection()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario selected = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        IntegrationScenario other = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        ITopicOrderDocumentService orders = scope.ServiceProvider.GetRequiredService<ITopicOrderDocumentService>();

        DomainException error = await Assert.ThrowsAsync<DomainException>(() => orders.ExportDocxAsync(
            new TopicOrderGenerateRequestDto(selected.SessionId, "42", 2026, [selected.GroupId, other.GroupId])));
        Assert.Contains("недійсну групу", error.Message, StringComparison.Ordinal);
        Assert.Null(await orders.GetFormAsync(Guid.NewGuid()));
        Assert.Null(await orders.ExportDocxAsync(new TopicOrderGenerateRequestDto(Guid.NewGuid(), null, null, [])));
    }
}
