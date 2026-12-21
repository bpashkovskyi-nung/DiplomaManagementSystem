using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Documents;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Storage.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class DocumentDownloadAccessTests
{
    [Theory]
    [InlineData("superadmin", DiplomaLifecycleStatus.AwaitingSupervisorFeedback, DefenceSessionStatus.Archived, true)]
    [InlineData("admin", DiplomaLifecycleStatus.AwaitingSupervisorFeedback, DefenceSessionStatus.Archived, true)]
    [InlineData("foreignAdmin", DiplomaLifecycleStatus.AwaitingExternalReview, DefenceSessionStatus.Active, false)]
    [InlineData("secretary", DiplomaLifecycleStatus.AwaitingSupervisorFeedback, DefenceSessionStatus.Active, true)]
    [InlineData("foreignSecretary", DiplomaLifecycleStatus.AwaitingExternalReview, DefenceSessionStatus.Active, false)]
    [InlineData("supervisor", DiplomaLifecycleStatus.AwaitingSupervisorFeedback, DefenceSessionStatus.Active, true)]
    [InlineData("pendingSupervisor", DiplomaLifecycleStatus.AwaitingSupervisorFeedback, DefenceSessionStatus.Active, false)]
    [InlineData("reviewer", DiplomaLifecycleStatus.AwaitingReviewerAssignment, DefenceSessionStatus.Active, false)]
    [InlineData("reviewer", DiplomaLifecycleStatus.AwaitingExternalReview, DefenceSessionStatus.Active, true)]
    [InlineData("reviewer", DiplomaLifecycleStatus.ExternalReviewCorrection, DefenceSessionStatus.Active, true)]
    [InlineData("supervisor", DiplomaLifecycleStatus.SupervisorFeedbackCorrection, DefenceSessionStatus.Active, true)]
    [InlineData("format", DiplomaLifecycleStatus.FormattingReviewCorrection, DefenceSessionStatus.Active, true)]
    [InlineData("format", DiplomaLifecycleStatus.AwaitingSupervisorFeedback, DefenceSessionStatus.Active, false)]
    [InlineData("format", DiplomaLifecycleStatus.AwaitingFormattingReview, DefenceSessionStatus.Active, true)]
    [InlineData("anti", DiplomaLifecycleStatus.AwaitingFormattingReview, DefenceSessionStatus.Active, false)]
    [InlineData("anti", DiplomaLifecycleStatus.AwaitingAntiPlagiarismClearance, DefenceSessionStatus.Active, true)]
    [InlineData("supervisor", DiplomaLifecycleStatus.AwaitingSupervisorFeedback, DefenceSessionStatus.Archived, false)]
    [InlineData("employee", DiplomaLifecycleStatus.AwaitingExternalReview, DefenceSessionStatus.Active, false)]
    [InlineData("student", DiplomaLifecycleStatus.AwaitingExternalReview, DefenceSessionStatus.Active, false)]
    public async Task OpenAsync_ScopedActorAndStep_OnlyReadsAuthorizedDocument(
        string actor, DiplomaLifecycleStatus step, DefenceSessionStatus status, bool allowed)
    {
        Guid user = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid documentId = Guid.NewGuid();
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DiplomaDocuments.Add(new DiplomaDocument
        {
            Id = documentId,
            StorageFileId = "stored",
            FileName = "work.pdf",
            MimeType = "application/pdf",
            Diploma = new Diploma
            {
                StudentId = actor == "student" ? user : Guid.NewGuid(),
                SupervisorId = actor is "supervisor" or "pendingSupervisor" ? user : Guid.NewGuid(),
                SupervisorAssignmentStatus = actor == "pendingSupervisor" ? SupervisorAssignmentStatus.Pending : SupervisorAssignmentStatus.Confirmed,
                ReviewerId = actor == "reviewer" ? user : Guid.NewGuid(),
                ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned,
                LifecycleStatus = step,
                DefenceSession = new DefenceSession { Id = session, DepartmentId = department, Status = status },
            },
        });
        await db.SaveChangesAsync();
        var auth = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>((method, args) =>
        {
            Assert.Equal(user, args[0]);
            return method.Name switch
            {
                nameof(IDepartmentAuthorizationService.IsSuperAdminAsync) => Task.FromResult(actor == "superadmin"),
                nameof(IDepartmentAuthorizationService.GetAdminDepartmentIdsAsync) => Task.FromResult<IReadOnlyList<Guid>>(
                    actor == "admin" ? [department] : actor == "foreignAdmin" ? [Guid.NewGuid()] : []),
                nameof(IDepartmentAuthorizationService.GetEmployeeDepartmentIdsAsync) => Task.FromResult<IReadOnlyList<Guid>>(
                    actor is "secretary" or "supervisor" or "pendingSupervisor" or "reviewer" or "format" or "anti" or "employee"
                        ? [department] : actor == "foreignSecretary" ? [Guid.NewGuid()] : []),
                _ => throw new InvalidOperationException(method.Name),
            };
        });
        var roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(user, args[0]);
            Assert.Equal(session, args[1]);
            return method.Name switch
            {
                nameof(IAnnualRoleQueries.CanAccessSessionAsSecretaryAsync) => Task.FromResult(actor is "secretary" or "foreignSecretary"),
                nameof(IAnnualRoleQueries.HasRoleForSessionAsync) => Task.FromResult(
                    actor == "format" && Equals(args[2], AnnualRoleType.FormattingReviewer)
                    || actor == "anti" && Equals(args[2], AnnualRoleType.AntiPlagiarismOfficer)),
                _ => throw new InvalidOperationException(method.Name),
            };
        });
        int reads = 0;
        var storage = WorkflowBoundaryTests.Stub.Make<IFileStorageService>((method, args) =>
        {
            Assert.Equal(nameof(IFileStorageService.OpenReadAsync), method.Name);
            Assert.Equal("stored", args[0]);
            reads++;
            return Task.FromResult<Stream>(new MemoryStream([1, 2, 3]));
        });
        var service = new DiplomaDocumentDownloadService(db, auth, roles, storage);
        var result = await service.OpenAsync(user, documentId);
        Assert.Equal(allowed, result is not null);
        Assert.Equal(allowed ? 1 : 0, reads);
        if (result is not null)
        {
            await using Stream content = result.Content;
            Assert.Equal("work.pdf", result.FileName);
            Assert.Equal(1, content.ReadByte());
        }
        Assert.Null(await service.OpenAsync(user, Guid.NewGuid()));
        Assert.Equal(allowed ? 1 : 0, reads);
    }
}
