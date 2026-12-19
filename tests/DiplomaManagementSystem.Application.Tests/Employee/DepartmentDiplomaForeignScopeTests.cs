using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DepartmentDiplomaForeignScopeTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task GetTimelineAsync_RolesInOtherScope_DeniesWithoutLoadingDocuments(
        bool hasOtherDepartment, bool hasOtherSession)
    {
        Guid actor = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        Guid otherDepartment = Guid.NewGuid();
        Guid otherSession = Guid.NewGuid();
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Diplomas.Add(new Diploma
        {
            Id = diploma,
            StudentId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Id = session, DepartmentId = department },
        });
        await db.SaveChangesAsync();

        var authorization = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>((method, args) =>
            method.Name switch
            {
                nameof(IDepartmentAuthorizationService.IsSuperAdminAsync) => Task.FromResult(false),
                nameof(IDepartmentAuthorizationService.GetAdminDepartmentIdsAsync) =>
                    Task.FromResult<IReadOnlyList<Guid>>(hasOtherDepartment ? [otherDepartment] : []),
                _ => throw new InvalidOperationException(method.Name),
            });
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) =>
        {
            Assert.Equal(nameof(IUserDisplayQueries.IsActiveDepartmentEmployeeAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(department, args[1]);
            return Task.FromResult(false);
        });
        var secretary = WorkflowBoundaryTests.Stub.Make<ISecretaryAccessService>((method, args) =>
        {
            Assert.Equal(nameof(ISecretaryAccessService.CanAccessSessionAsync), method.Name);
            Assert.Equal(actor, args[0]);
            Assert.Equal(session, args[1]);
            Assert.NotEqual(otherSession, args[1]);
            IReadOnlyCollection<Guid> accessibleSessions = hasOtherSession ? [otherSession] : [];
            return Task.FromResult(accessibleSessions.Contains((Guid)args[1]!));
        });

        Assert.Null(await new DepartmentDiplomaReadService(db, users, null!, null!, authorization, secretary)
            .GetTimelineAsync(actor, diploma));
    }
}
