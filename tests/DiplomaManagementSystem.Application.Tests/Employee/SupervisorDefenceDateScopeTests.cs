using DiplomaManagementSystem.Application.Authorization.Contracts;
using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class SupervisorDefenceDateScopeTests
{
    [Fact]
    public async Task RequestAsSupervisorAsync_OptionFromOtherSession_RejectsBeforeSaving()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid supervisor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid diplomaId = Guid.NewGuid();
        Guid optionId = Guid.NewGuid();
        db.Diplomas.Add(new Diploma
        {
            Id = diplomaId,
            DefenceSessionId = session,
            SupervisorId = supervisor,
            DefenceSession = new DefenceSession { Id = session, Status = DefenceSessionStatus.Active },
        });
        db.DefenceDateOptions.Add(new DefenceDateOption { Id = optionId, DefenceSessionId = Guid.NewGuid() });
        await db.SaveChangesAsync();
        var auth = WorkflowBoundaryTests.Stub.Make<IDiplomaAuthorizationService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaAuthorizationService.EnsureCanPerformAsync), method.Name);
            Assert.Equal(supervisor, args[0]);
            Assert.Equal(diplomaId, args[1]);
            return Task.CompletedTask;
        });
        var guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        DefenceDateRequestService service = new(db, guard, auth, null!, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.RequestAsSupervisorAsync(supervisor, new RequestDefenceDateDto(diplomaId, optionId)));

        Assert.Contains("not available", error.Message, StringComparison.Ordinal);
        Assert.Empty(db.DefenceDatePreferences);
    }
}
