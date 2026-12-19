using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DepartmentDiplomaReadBoundaryTests
{
    [Fact]
    public async Task GetTimelineAsync_MissingDiploma_DoesNotCheckPermissions()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        DepartmentDiplomaReadService service = new(db, null!, null!, null!, null!, null!);
        Assert.Null(await service.GetTimelineAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public async Task GetTimelineAsync_ForeignDepartment_ReturnsNullBeforeLoadingDocuments()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid diplomaId = Guid.NewGuid();
        Guid departmentId = Guid.NewGuid();
        Guid employeeId = Guid.NewGuid();
        db.Diplomas.Add(new Diploma
        {
            Id = diplomaId,
            StudentId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Id = Guid.NewGuid(), DepartmentId = departmentId },
        });
        await db.SaveChangesAsync();
        IDepartmentAuthorizationService authorization = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>(
            (method, _) => method.Name switch
            {
                nameof(IDepartmentAuthorizationService.IsSuperAdminAsync) => Task.FromResult(false),
                nameof(IDepartmentAuthorizationService.GetAdminDepartmentIdsAsync) =>
                    Task.FromResult<IReadOnlyList<Guid>>([Guid.NewGuid()]),
                _ => throw new InvalidOperationException(method.Name),
            });
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) =>
        {
            Assert.Equal(nameof(IUserDisplayQueries.IsActiveDepartmentEmployeeAsync), method.Name);
            Assert.Equal(employeeId, args[0]);
            Assert.Equal(departmentId, args[1]);
            return Task.FromResult(false);
        });
        ISecretaryAccessService secretary = WorkflowBoundaryTests.Stub.Make<ISecretaryAccessService>((method, args) =>
        {
            Assert.Equal(nameof(ISecretaryAccessService.CanAccessSessionAsync), method.Name);
            Assert.Equal(employeeId, args[0]);
            return Task.FromResult(false);
        });
        DepartmentDiplomaReadService service = new(db, users, null!, null!, authorization, secretary);
        Assert.Null(await service.GetTimelineAsync(employeeId, diplomaId));
    }
}
