using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class StudentDocumentUploadCoverageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadStudentWorkAsync_ExistingFolder_SavesVersionAndResumesCorrection(bool correction)
    {
        Guid student = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSessionId = Guid.NewGuid(),
            StorageFolderId = "folder",
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active, Type = DefenceSessionType.Master },
            SupervisorId = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            LifecycleStatus = DiplomaLifecycleStatus.DocumentsInProgress,
            AwaitingAdmissionCorrection = correction,
            CurrentAdmissionStep = AdmissionStep.SupervisorFeedback,
            TopicVersions = [new DiplomaTopicVersion { Status = TopicVersionStatus.Approved }]
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IDiplomaDocumentQueries docs = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentQueries>((_, _) => Task.FromResult(2));
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, _) =>
            Task.FromResult(new Dictionary<Guid, string> { [student] = "Student Name" }));
        IAdmissionStepQueries steps = WorkflowBoundaryTests.Stub.Make<IAdmissionStepQueries>((_, _) =>
            Task.FromResult(new List<DiplomaAdmissionStepAttempt>()));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IFileStorageService storage = WorkflowBoundaryTests.Stub.Make<IFileStorageService>((method, args) => method.Name switch
        {
            nameof(IFileStorageService.FolderExistsAsync) => Task.FromResult(true),
            nameof(IFileStorageService.UploadFileAsync) => Task.FromResult(new StoredFileResult("id", "work.pdf", "application/pdf", 1)),
            nameof(IFileStorageService.GetViewUrlAsync) => Task.FromResult("/file/id"),
            _ => throw new InvalidOperationException(method.Name)
        });
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) => { effects.Add("audit"); return Task.CompletedTask; });
        var notify = WorkflowBoundaryTests.Stub.Make<DiplomaManagementSystem.Application.Notifications.Contracts.IDiplomaStatusNotificationPublisher>(
            (_, _) => { effects.Add("notify"); return Task.CompletedTask; });
        DiplomaDocumentService service = new(db, queries, docs, users, steps, guard, null!,
            new DiplomaLifecycleService(new AdmissionReadinessService()), storage,
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { AllowedExtensions = [".pdf"] }), audit, notify, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        using MemoryStream stream = new([1]);
        var result = await service.UploadStudentWorkAsync(student, diploma.Id, new UploadFileContent(stream, "work.pdf", "application/pdf", 1));
        Assert.Equal(2, result.VersionNumber);
        Assert.Equal("/file/id", result.ViewUrl);
        Assert.Equal(student, Assert.Single(db.DiplomaDocuments).UploadedById);
        Assert.False(diploma.AwaitingAdmissionCorrection);
        Assert.Equal(correction ? new[] { "audit", "save", "notify" } : new[] { "audit", "save" }, effects);
    }
}
