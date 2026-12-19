using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryCommentCoverageTests
{
    [Fact]
    public async Task AddCommentAsync_ValidSession_SavesTrimmedCommentAndAudit()
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Diploma diploma = new() { Id = Guid.NewGuid(), DefenceSessionId = session, DefenceSession = new DefenceSession { Id = session } };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, args) =>
        {
            DiplomaWritableCriteria criteria = Assert.IsType<DiplomaWritableCriteria>(args[0]);
            Assert.Equal(session, criteria.SessionId);
            return Task.FromResult<Diploma?>(diploma);
        });
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, args) =>
        {
            Assert.Equal(DiplomaAction.AddSecretaryComment, args[2]);
            return Task.CompletedTask;
        });
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, args) =>
        {
            AuditLogEntry entry = Assert.IsType<AuditLogEntry>(args[0]);
            Assert.Equal("AddComment", entry.Action);
            Assert.Equal("note", entry.NewValue);
            effects.Add("audit");
            return Task.CompletedTask;
        });
        SecretaryDiplomaActionService service = new(db, guard, audit, auth, queries, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!);
        await service.AddCommentAsync(actor, session, new AddCommentDto(diploma.Id, " note "));
        DiplomaComment comment = Assert.Single(db.DiplomaComments);
        Assert.Equal(actor, comment.AuthorId);
        Assert.Equal("note", comment.Body);
        Assert.Equal(new[] { "audit", "save" }, effects);
    }
}
