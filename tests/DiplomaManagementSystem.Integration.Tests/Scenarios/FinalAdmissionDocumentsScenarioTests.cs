using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Integration.Tests.Support;
using DiplomaManagementSystem.Integration.Tests.Web;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class FinalAdmissionDocumentsScenarioTests(PostgreSqlFixture fixture)
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task AdmitAsync_ReviewFileCombinations_RequiresBoth(bool supervisorFile, bool reviewerFile)
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        await CompleteCheckpointsWithoutReviewFilesAsync(services, scenario);

        IDiplomaDocumentService documents = services.GetRequiredService<IDiplomaDocumentService>();
        if (supervisorFile)
        {
            await documents.UploadReviewDocumentAsync(scenario.SupervisorId, scenario.DiplomaId,
                AdmissionStep.SupervisorFeedback, IntegrationTestDocuments.CreatePdf("feedback.pdf"));
        }

        if (reviewerFile)
        {
            await documents.UploadReviewDocumentAsync(scenario.ReviewerId, scenario.DiplomaId,
                AdmissionStep.ExternalReview, IntegrationTestDocuments.CreatePdf("review.pdf"));
        }

        DiplomaDetailsDto details = await IntegrationScenarioAssertions.GetDiplomaDetailsAsync(services, scenario);
        Assert.Equal(supervisorFile, details.Documents.LatestSupervisorFeedback is not null);
        Assert.Equal(reviewerFile, details.Documents.LatestExternalReview is not null);
        Assert.Equal(supervisorFile && reviewerFile, details.Actions.CanAdmit);
        if (!supervisorFile || !reviewerFile)
        {
            Assert.Contains("файл відгуку керівника та файл рецензії", details.Actions.AdmitBlockedReason, StringComparison.Ordinal);
        }

        ISecretaryDiplomaActionService secretary = services.GetRequiredService<ISecretaryDiplomaActionService>();
        if (supervisorFile && reviewerFile)
        {
            await secretary.AdmitAsync(scenario.SecretaryId, scenario.SessionId, new AdmitDiplomaDto(scenario.DiplomaId));
        }
        else
        {
            DomainException exception = await Assert.ThrowsAsync<DomainException>(() =>
                secretary.AdmitAsync(scenario.SecretaryId, scenario.SessionId, new AdmitDiplomaDto(scenario.DiplomaId)));
            Assert.Contains("файл відгуку керівника та файл рецензії", exception.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task UploadReviewDocumentAsync_WrongRoleOrAfterAdmission_RejectsChangesAndVersionsIncrement()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        await CompleteCheckpointsWithoutReviewFilesAsync(services, scenario);
        IDiplomaDocumentService documents = services.GetRequiredService<IDiplomaDocumentService>();

        await Assert.ThrowsAsync<DomainException>(() => documents.UploadReviewDocumentAsync(
            scenario.ReviewerId, scenario.DiplomaId, AdmissionStep.SupervisorFeedback,
            IntegrationTestDocuments.CreatePdf("wrong.pdf")));
        await Assert.ThrowsAsync<DomainException>(() => documents.UploadReviewDocumentAsync(
            scenario.SupervisorId, scenario.DiplomaId, AdmissionStep.ExternalReview,
            IntegrationTestDocuments.CreatePdf("wrong.pdf")));

        DiplomaDocumentDto first = await documents.UploadReviewDocumentAsync(scenario.SupervisorId,
            scenario.DiplomaId, AdmissionStep.SupervisorFeedback, IntegrationTestDocuments.CreatePdf("feedback.pdf"));
        DiplomaDocumentDto updated = await documents.UploadReviewDocumentAsync(scenario.SupervisorId,
            scenario.DiplomaId, AdmissionStep.SupervisorFeedback, IntegrationTestDocuments.CreatePdf("feedback-v2.pdf"));
        Assert.Equal(first.VersionNumber + 1, updated.VersionNumber);
        DiplomaDocumentDto review = await documents.UploadReviewDocumentAsync(scenario.ReviewerId, scenario.DiplomaId,
            AdmissionStep.ExternalReview, IntegrationTestDocuments.CreatePdf("review.pdf"));
        DiplomaDocumentDto updatedReview = await documents.UploadReviewDocumentAsync(scenario.ReviewerId, scenario.DiplomaId,
            AdmissionStep.ExternalReview, IntegrationTestDocuments.CreatePdf("review-v2.pdf"));
        Assert.Equal(review.VersionNumber + 1, updatedReview.VersionNumber);
        await services.GetRequiredService<ISecretaryDiplomaActionService>().AdmitAsync(
            scenario.SecretaryId, scenario.SessionId, new AdmitDiplomaDto(scenario.DiplomaId));

        foreach ((Guid actor, AdmissionStep step) in new[]
                 {
                     (scenario.SupervisorId, AdmissionStep.SupervisorFeedback),
                     (scenario.ReviewerId, AdmissionStep.ExternalReview),
                 })
        {
            await Assert.ThrowsAsync<DomainException>(() => documents.UploadReviewDocumentAsync(
                actor, scenario.DiplomaId, step, IntegrationTestDocuments.CreatePdf("late.pdf")));
        }
    }

    [Fact]
    public async Task UploadReviewDocumentAsync_ConcurrentUpdates_AllocatesDistinctVersions()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope setup = provider.CreateAsyncScope();
        await CompleteCheckpointsWithoutReviewFilesAsync(setup.ServiceProvider, scenario);

        async Task<DiplomaDocumentDto> UploadAsync()
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IDiplomaDocumentService>().UploadReviewDocumentAsync(
                scenario.SupervisorId, scenario.DiplomaId, AdmissionStep.SupervisorFeedback,
                IntegrationTestDocuments.CreatePdf("feedback.pdf"));
        }

        DiplomaDocumentDto[] results = await Task.WhenAll(UploadAsync(), UploadAsync());
        Assert.Equal(2, results.Select(document => document.VersionNumber).Distinct().Count());
        Assert.NotEqual(results[0].ViewUrl, results[1].ViewUrl);
    }

    private static async Task CompleteCheckpointsWithoutReviewFilesAsync(IServiceProvider services, IntegrationScenario scenario)
    {
        await WorkflowScenarioRunner.RunUpToSupervisorFeedbackStepAsync(services, scenario);
        IAdmissionReviewService review = services.GetRequiredService<IAdmissionReviewService>();
        await review.CompleteSupervisorFeedbackAsync(scenario.SupervisorId,
            new CompleteCheckpointDto(scenario.DiplomaId, CheckpointOutcome.Approved, null), null);
        await review.CompleteFormattingReviewAsync(scenario.FormattingId,
            new CompleteCheckpointDto(scenario.DiplomaId, CheckpointOutcome.Approved, null));
        await Assert.ThrowsAsync<DomainException>(() => review.CompleteAntiPlagiarismAsync(scenario.AntiPlagiarismId,
            new CompleteCheckpointDto(scenario.DiplomaId, CheckpointOutcome.Approved, null), null));
        await review.CompleteAntiPlagiarismAsync(scenario.AntiPlagiarismId,
            new CompleteCheckpointDto(scenario.DiplomaId, CheckpointOutcome.Approved, null),
            IntegrationTestDocuments.CreatePdf("anti-plagiarism.pdf"));
        await review.CompleteExternalReviewAsync(scenario.ReviewerId,
            new CompleteCheckpointDto(scenario.DiplomaId, CheckpointOutcome.Approved, "OK"), null);
    }
}
