using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class DocumentAttemptBoundaryCoverageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadCheckpointDocument_MissingOrWrongAttempt_DoesNotUpload(bool missing)
    {
        Guid diplomaId = Guid.NewGuid();
        Guid attemptId = Guid.NewGuid();
        Diploma diploma = new() { Id = diplomaId, DefenceSession = new DefenceSession() };
        IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        IDiplomaQueries diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, args) =>
        {
            Assert.Equal(diplomaId, args[0]);
            Assert.Equal(attemptId, args[1]);
            return Task.FromResult<DiplomaAdmissionStepAttempt?>(missing ? null : new() { Step = AdmissionStep.FormattingReview });
        });
        DiplomaDocumentService service = new(null!, diplomas, null!, null!, steps, guard, auth,
            null!, null!, Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { AllowedExtensions = [".pdf"] }), null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        using MemoryStream stream = new([1]);
        DomainException error = await Assert.ThrowsAsync<DomainException>(() => service.UploadCheckpointDocumentAsync(
            Guid.NewGuid(), diplomaId, AdmissionStep.AntiPlagiarismClearance, attemptId,
            new UploadFileContent(stream, "report.pdf", "application/pdf", 1)));
        Assert.Contains(missing ? "not found" : "does not match", error.Message);
    }

    [Fact]
    public async Task UploadCheckpointDocument_UnsupportedStep_RejectsBeforeDependencies()
    {
        DiplomaDocumentService service = new(null!, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        using MemoryStream stream = new([1]);
        await Assert.ThrowsAsync<DomainException>(() => service.UploadCheckpointDocumentAsync(
            Guid.NewGuid(), Guid.NewGuid(), AdmissionStep.FormattingReview, Guid.NewGuid(),
            new UploadFileContent(stream, "report.pdf", "application/pdf", 1)));
    }
}
