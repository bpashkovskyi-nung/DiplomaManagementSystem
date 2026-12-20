using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class CheckpointDocumentStorageTests
{
    [Fact]
    public async Task UploadCheckpointDocumentAsync_AccessDenied_DoesNotTouchStorage()
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        DomainException denied = new("denied");
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(diploma, args[1]);
            Assert.Equal(DiplomaAction.CompleteAntiPlagiarism, args[2]);
            throw denied;
        });
        DiplomaDocumentService service = new(null!, null!, null!, null!, null!, null!, authorization,
            null!, null!, null!, null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        UploadFileContent file = new(Stream.Null, "report.pdf", "application/pdf", 1);

        Assert.Same(denied, await Assert.ThrowsAsync<DomainException>(() =>
            service.UploadCheckpointDocumentAsync(actor, diploma, AdmissionStep.AntiPlagiarismClearance, Guid.NewGuid(), file)));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public async Task UploadCheckpointDocumentAsync_PersistenceOutcome_CompensatesOnlyOnFailure(
        bool failSave, bool failCleanup, bool cancelSave)
    {
        Guid actor = Guid.NewGuid();
        Guid diplomaId = Guid.NewGuid();
        Guid attemptId = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = diplomaId,
            StudentId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Type = DefenceSessionType.Master },
            StorageFolderId = "folder",
        };
        DiplomaAdmissionStepAttempt attempt = new()
        {
            Id = attemptId,
            Step = AdmissionStep.AntiPlagiarismClearance,
            AttemptNumber = 2,
        };
        using DocumentContext context = new(new DbContextOptionsBuilder<DocumentContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        InvalidOperationException persistenceError = new("save failed");
        IApplicationDbContext db = WorkflowBoundaryTests.Stub.Make<IApplicationDbContext>((method, _) =>
        {
            if (method.Name == "get_DiplomaDocuments")
            {
                return context.Documents;
            }

            Assert.Equal(nameof(IApplicationDbContext.SaveChangesAsync), method.Name);
            effects.Add("save");
            return cancelSave ? Task.FromCanceled<int>(new CancellationToken(true)) : failSave ? Task.FromException<int>(persistenceError) : Task.FromResult(1);
        });
        IDiplomaAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(diplomaId, args[1]);
            Assert.Equal(DiplomaAction.CompleteAntiPlagiarism, args[2]);
            return Task.CompletedTask;
        });
        IDiplomaQueries diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, args) =>
        {
            Assert.Same(diploma.DefenceSession, args[0]);
            return null;
        });
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, args) =>
        {
            Assert.Equal(diplomaId, args[0]);
            Assert.Equal(attemptId, args[1]);
            return Task.FromResult<DiplomaAdmissionStepAttempt?>(attempt);
        });
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, _) =>
            Task.FromResult(new Dictionary<Guid, string> { [diploma.StudentId] = "Student One", [actor] = "Officer One" }));
        IFileStorageService storage = WorkflowBoundaryTests.Stub.Make<IFileStorageService>((method, args) =>
        {
            switch (method.Name)
            {
                case nameof(IFileStorageService.FolderExistsAsync):
                    return Task.FromResult(true);
                case nameof(IFileStorageService.UploadFileAsync):
                    Assert.Equal("folder", args[0]);
                    effects.Add("upload");
                    return Task.FromResult(new StoredFileResult("file-id", "report.pdf", "application/pdf", 1));
                case nameof(IFileStorageService.DeleteFileAsync):
                    Assert.Equal("file-id", args[0]);
                    Assert.Equal(CancellationToken.None, args[1]);
                    effects.Add("delete");
                    return failCleanup ? Task.FromException(new IOException("cleanup failed")) : Task.CompletedTask;
                case nameof(IFileStorageService.GetViewUrlAsync):
                    return Task.FromResult("/test/file-id");
                default:
                    throw new InvalidOperationException(method.Name);
            }
        });
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) =>
        {
            effects.Add("audit");
            return Task.CompletedTask;
        });
        DiplomaDocumentService service = new(db, diplomas, null!, users, steps, guard, authorization, null!, storage,
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { AllowedExtensions = [".pdf"] }), audit, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        using MemoryStream stream = new([1]);
        UploadFileContent file = new(stream, "report.pdf", "application/pdf", 1);
        Task<DiplomaDocumentDto> operation = service.UploadCheckpointDocumentAsync(
            actor, diplomaId, AdmissionStep.AntiPlagiarismClearance, attemptId, file);

        if (failSave)
        {
            if (cancelSave)
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
            }
            else
            {
                Assert.Same(persistenceError, await Assert.ThrowsAsync<InvalidOperationException>(() => operation));
            }
            Assert.Equal(new[] { "upload", "audit", "save", "delete" }, effects);
        }
        else
        {
            var result = await operation;
            Assert.Equal("/test/file-id", result.ViewUrl);
            Assert.Equal(attemptId, Assert.Single(context.Documents.Local).AdmissionStepAttemptId);
            Assert.Equal(2, Assert.Single(context.Documents.Local).VersionNumber);
            Assert.Equal(new[] { "upload", "audit", "save" }, effects);
        }
    }

    private sealed class DocumentContext(DbContextOptions<DocumentContext> options) : DbContext(options)
    {
        public DbSet<DiplomaDocument> Documents => Set<DiplomaDocument>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<DiplomaDocument>()
                .Ignore(document => document.Diploma)
                .Ignore(document => document.AdmissionStepAttempt);
        }
    }
}
