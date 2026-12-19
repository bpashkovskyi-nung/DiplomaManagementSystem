using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class ReviewDocumentTransactionTests
{
    [Theory]
    [InlineData(AdmissionStep.SupervisorFeedback, DiplomaDocumentKind.SupervisorFeedback, DiplomaAction.CompleteSupervisorCheckpoint)]
    [InlineData(AdmissionStep.ExternalReview, DiplomaDocumentKind.ExternalReview, DiplomaAction.CompleteExternalReview)]
    public async Task UploadReviewDocumentAsync_ValidStep_LinksPassingAttemptAndSavesVersion(
        AdmissionStep step, DiplomaDocumentKind kind, DiplomaAction action)
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        Guid actor = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        Guid attemptId = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSessionId = Guid.NewGuid(),
            StorageFolderId = "folder",
            DefenceSession = new DefenceSession { Type = DefenceSessionType.Master, Status = DefenceSessionStatus.Active }
        };
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        var docs = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentQueries>((method, _) =>
        {
            Assert.Equal(nameof(IDiplomaDocumentQueries.GetNextVersionNumberAsync), method.Name);
            return Task.FromResult(4);
        });
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, _) =>
            Task.FromResult(new Dictionary<Guid, string> { [student] = "Student", [actor] = "Actor" }));
        var steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) => Task.FromResult(
            new List<DiplomaAdmissionStepAttempt>
            {
                new() { Id = attemptId, Step = step, Outcome = CheckpointOutcome.Approved, AttemptNumber = 1 },
                new() { Id = Guid.NewGuid(), Step = step, Outcome = CheckpointOutcome.NotApproved, AttemptNumber = 2 }
            }));
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(action, args[2]);
            effects.Add("authorize");
            return Task.CompletedTask;
        });
        var storage = WorkflowBoundaryTests.Stub.Make<IFileStorageService>((method, args) => method.Name switch
        {
            nameof(IFileStorageService.FolderExistsAsync) => Task.FromResult(true),
            nameof(IFileStorageService.UploadFileAsync) => Upload(),
            nameof(IFileStorageService.GetViewUrlAsync) => Task.FromResult("/file"),
            _ => throw new InvalidOperationException(method.Name)
        });
        Task<StoredFileResult> Upload()
        {
            effects.Add("upload");
            return Task.FromResult(new StoredFileResult("file", "review.pdf", "application/pdf", 1));
        }

        var audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            Assert.Equal("UploadCheckpointDocument", Assert.IsType<AuditLogEntry>(args[0]).Action);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        DiplomaDocumentService service = new(db, queries, docs, users, steps, guard, auth,
            new DiplomaLifecycleService(new AdmissionReadinessService()), storage,
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { AllowedExtensions = [".pdf"] }), audit, null!);
        using MemoryStream stream = new([1]);

        var result = await service.UploadReviewDocumentAsync(actor, diploma.Id, step, new UploadFileContent(stream, "review.pdf", "application/pdf", 1));

        Assert.Equal(kind, result.Kind);
        Assert.Equal(4, result.VersionNumber);
        Assert.Equal(attemptId, result.AdmissionStepAttemptId);
        Assert.Equal("/file", result.ViewUrl);
        Assert.Equal(actor, Assert.Single(db.DiplomaDocuments).UploadedById);
        Assert.Equal(new[] { "authorize", "upload", "audit", "save" }, effects);
    }

    [Fact]
    public async Task UploadReviewDocumentAsync_Admitted_RejectsBeforeStorage()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(new Diploma
        {
            AdmissionStatus = DiplomaAdmissionStatus.Admitted,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active }
        }));
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        DiplomaDocumentService service = new(db, queries, null!, null!, null!, guard, auth, null!, null!, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.UploadReviewDocumentAsync(Guid.NewGuid(), Guid.NewGuid(), AdmissionStep.ExternalReview,
                new UploadFileContent(Stream.Null, "review.pdf", "application/pdf", 1)));

        Assert.Contains("Після допуску", error.Message);
        Assert.Empty(db.DiplomaDocuments);
    }
}
