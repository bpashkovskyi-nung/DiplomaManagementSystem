using DiplomaManagementSystem.Application.Common;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class AdmissionArchivedBoundaryTests
{
    [Fact]
    public async Task CompleteFormattingReviewAsync_ArchivedSession_RejectsBeforeAuthorization()
    {
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Archived },
        };
        using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) =>
            Task.FromResult<Diploma?>(diploma));
        AdmissionReviewService service = new(db, new ArchiveGuard(), null!, queries, null!, null!, null!,
            null!, null!, null!, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.CompleteFormattingReviewAsync(Guid.NewGuid(),
                new CompleteCheckpointDto(diploma.Id, CheckpointOutcome.Approved, null)));

        Assert.Equal("Defence session is archived.", error.Message);
        Assert.Empty(diploma.AdmissionStepAttempts);
    }
}
