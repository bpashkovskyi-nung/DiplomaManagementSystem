using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryDateCoverageTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ConfirmDefenceDateAsync_AdmissionAndAvailability_EnforcesBoth(bool admitted, bool available)
    {
        Guid session = Guid.NewGuid();
        DateOnly date = new(2027, 6, 15);
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = session,
            DefenceSession = new DefenceSession { Id = session, Status = DefenceSessionStatus.Active },
            LifecycleStatus = admitted ? DiplomaLifecycleStatus.Admitted : DiplomaLifecycleStatus.WorkInProgressByStudent
        };
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        if (available)
        {
            db.DefenceDateOptions.Add(new DefenceDateOption { Id = Guid.NewGuid(), DefenceSessionId = session, Date = date });
        }

        db.DefenceDateOptions.Add(new DefenceDateOption { Id = Guid.NewGuid(), DefenceSessionId = Guid.NewGuid(), Date = date.AddDays(1) });
        await db.SaveChangesAsync();
        List<string> effects = [];
        db.SavingChanges += (_, _) => effects.Add("save");
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        IDiplomaAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((_, _) => Task.CompletedTask);
        IAuditLogWriter audit = WorkflowBoundaryTests.Stub.Make<IAuditLogWriter>((_, _) => { effects.Add("audit"); return Task.CompletedTask; });
        SecretaryDiplomaActionService service = new(db, guard, audit, auth, queries, null!, null!, null!, null!,
            null!, new DiplomaAdmissionService(), null!, null!, null!, null!);
        Task action = service.ConfirmDefenceDateAsync(Guid.NewGuid(), session, new ConfirmDefenceDateDto(diploma.Id, date));
        if (!admitted || !available)
        {
            await Assert.ThrowsAsync<DomainException>(() => action);
            Assert.Null(diploma.DefenceDate);
            Assert.Empty(effects);
            return;
        }

        await action;
        Assert.Equal(date, diploma.DefenceDate);
        Assert.Equal(new[] { "audit", "save" }, effects);
    }
}
