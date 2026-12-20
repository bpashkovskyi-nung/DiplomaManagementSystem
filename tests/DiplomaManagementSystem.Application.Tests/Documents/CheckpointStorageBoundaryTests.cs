using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class CheckpointStorageBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadCheckpointDocumentAsync_NewFolder_CleansUpOnPersistenceFailure(bool failSave)
    {
        Guid student = Guid.NewGuid();
        Guid actor = Guid.NewGuid();
        Guid attemptId = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSessionId = Guid.NewGuid(),
            StorageFolderId = "stale",
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active, Type = DefenceSessionType.Master }
        };
        DiplomaAdmissionStepAttempt attempt = new()
        {
            Id = attemptId,
            Step = AdmissionStep.AntiPlagiarismClearance,
            AttemptNumber = 3
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        IOException failure = new("save failed");
        if (failSave)
        {
            db.SavingChanges += (_, _) => throw failure;
        }

        List<string> effects = [];
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        var steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) => Task.FromResult<DiplomaAdmissionStepAttempt?>(attempt));
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, _) => method.Name switch
        {
            nameof(IUserDisplayQueries.GetStudentStorageContextAsync) => Task.FromResult<StudentStorageContext?>(new(student, group, "Group", "Student Name")),
            nameof(IUserDisplayQueries.LoadFullNamesAsync) => Task.FromResult(new Dictionary<Guid, string> { [student] = "Student Name", [actor] = "Actor Name" }),
            _ => throw new InvalidOperationException(method.Name)
        });
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(diploma.Id, args[1]);
            Assert.Equal(DiplomaAction.CompleteAntiPlagiarism, args[2]);
            return Task.CompletedTask;
        });
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        int folderCount = 0;
        var storage = WorkflowBoundaryTests.Stub.Make<IFileStorageService>((method, args) =>
        {
            switch (method.Name)
            {
                case nameof(IFileStorageService.FolderExistsAsync):
                    Assert.Equal("stale", args[0]);
                    return Task.FromResult(false);
                case nameof(IFileStorageService.EnsureFolderAsync):
                    Assert.Equal(folderCount == 0 ? null : $"folder-{folderCount}", args[0]);
                    return Task.FromResult($"folder-{++folderCount}");
                case nameof(IFileStorageService.UploadFileAsync):
                    Assert.Equal($"folder-{folderCount}", args[0]);
                    Assert.EndsWith("_v3.pdf", (string)args[1]!);
                    Assert.Equal("application/pdf", ((UploadFileContent)args[2]!).ContentType);
                    effects.Add("upload");
                    return Task.FromResult(new StoredFileResult("file", "report.pdf", "application/pdf", 1));
                case nameof(IFileStorageService.DeleteFileAsync):
                    Assert.Equal("file", args[0]);
                    effects.Add("delete");
                    return Task.CompletedTask;
                case nameof(IFileStorageService.GetViewUrlAsync):
                    effects.Add("view");
                    return Task.FromResult("/file");
                default: throw new InvalidOperationException(method.Name);
            }
        });
        var audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) => { effects.Add("audit"); return Task.CompletedTask; });
        DiplomaDocumentService service = new(db, queries, null!, users, steps, guard, auth, null!, storage,
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { AllowedExtensions = [".pdf"] }), audit, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        using MemoryStream stream = new([1]);
        UploadFileContent file = new(stream, "report.PDF", "application/octet-stream", 1);

        if (failSave)
        {
            Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => service.UploadCheckpointDocumentAsync(actor, diploma.Id, AdmissionStep.AntiPlagiarismClearance, attemptId, file)));
            Assert.Equal(new[] { "upload", "audit", "delete" }, effects);
            Assert.Empty(db.DiplomaDocuments.AsNoTracking());
        }
        else
        {
            var result = await service.UploadCheckpointDocumentAsync(actor, diploma.Id, AdmissionStep.AntiPlagiarismClearance, attemptId, file);
            Assert.Equal(3, result.VersionNumber);
            Assert.Equal(attemptId, result.AdmissionStepAttemptId);
            Assert.Equal(DiplomaDocumentKind.AntiPlagiarismReport, result.Kind);
            Assert.Equal("/file", result.ViewUrl);
            Assert.Equal(actor, Assert.Single(db.DiplomaDocuments).UploadedById);
            Assert.Equal(new[] { "upload", "audit", "view" }, effects);
        }

        Assert.True(folderCount > 1);
        Assert.Equal($"folder-{folderCount}", diploma.StorageFolderId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadCheckpointDocumentAsync_InvalidAttempt_RejectsBeforeStorage(bool found)
    {
        Guid diplomaId = Guid.NewGuid();
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        var queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(new Diploma
        {
            Id = diplomaId,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active }
        }));
        var steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
            Task.FromResult(found ? new DiplomaAdmissionStepAttempt { Step = AdmissionStep.FormattingReview } : null));
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        DiplomaDocumentService service = new(null!, queries, null!, null!, steps, guard, auth, null!, null!,
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { AllowedExtensions = [".pdf"] }), null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        using MemoryStream stream = new([1]);
        DomainException error = await Assert.ThrowsAsync<DomainException>(() => service.UploadCheckpointDocumentAsync(
            Guid.NewGuid(), diplomaId, AdmissionStep.AntiPlagiarismClearance, Guid.NewGuid(),
            new UploadFileContent(stream, "report.pdf", "application/pdf", 1)));
        Assert.Contains(found ? "does not match" : "not found", error.Message);
    }
}
