using DiplomaManagementSystem.Application.Audit.Contracts;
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
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class CheckpointAuditFailureTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadCheckpointDocumentAsync_AuditFails_DeletesUploadAndPreservesOriginalError(bool cleanupFails)
    {
        Guid actor = Guid.NewGuid();
        Guid attemptId = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            DefenceSessionId = Guid.NewGuid(),
            StorageFolderId = "folder",
            DefenceSession = new DefenceSession { Type = DefenceSessionType.Master, Status = DefenceSessionStatus.Active }
        };
        DiplomaAdmissionStepAttempt attempt = new()
        {
            Id = attemptId,
            Step = AdmissionStep.AntiPlagiarismClearance,
            AttemptNumber = 2
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IOException auditError = new("audit unavailable");
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        var diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        var steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
            Task.FromResult<DiplomaAdmissionStepAttempt?>(attempt));
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, _) =>
            Task.FromResult(new Dictionary<Guid, string> { [diploma.StudentId] = "Student", [actor] = "Officer" }));
        var storage = WorkflowBoundaryTests.Stub.Make<IFileStorageService>((method, args) =>
        {
            switch (method.Name)
            {
                case nameof(IFileStorageService.FolderExistsAsync):
                    return Task.FromResult(true);
                case nameof(IFileStorageService.UploadFileAsync):
                    effects.Add("upload");
                    return Task.FromResult(new StoredFileResult("uploaded", "report.pdf", "application/pdf", 1));
                case nameof(IFileStorageService.DeleteFileAsync):
                    Assert.Equal("uploaded", args[0]);
                    Assert.Equal(CancellationToken.None, args[1]);
                    effects.Add("delete");
                    return cleanupFails ? Task.FromException(new IOException("cleanup unavailable")) : Task.CompletedTask;
                default:
                    throw new InvalidOperationException(method.Name);
            }
        });
        var audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) =>
        {
            effects.Add("audit");
            return Task.FromException(auditError);
        });
        DiplomaDocumentService service = new(db, diplomas, null!, users, steps, guard, auth, null!, storage,
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { AllowedExtensions = [".pdf"] }),
            audit, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        using MemoryStream stream = new([1]);

        IOException error = await Assert.ThrowsAsync<IOException>(() => service.UploadCheckpointDocumentAsync(
            actor, diploma.Id, AdmissionStep.AntiPlagiarismClearance, attemptId,
            new UploadFileContent(stream, "report.pdf", "application/pdf", 1)));

        Assert.Same(auditError, error);
        Assert.Equal(new[] { "upload", "audit", "delete" }, effects);
        Assert.Empty(db.DiplomaDocuments.AsNoTracking());
    }
}
