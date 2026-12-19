using DiplomaManagementSystem.Application.Admin.DefenceSessions;
using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Tests.Departments;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Admin;

public sealed class DefenceSessionStudentCountTests
{
    [Fact]
    public async Task GetDetails_CountsOnlyStudentsInSessionGroups()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid department = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Guid foreignSession = Guid.NewGuid();
        db.DefenceSessions.AddRange(
            new DefenceSession { Id = session, DepartmentId = department },
            new DefenceSession { Id = foreignSession, DepartmentId = Guid.NewGuid() });
        db.StudyGroups.AddRange(
            new StudyGroup { Id = group, DefenceSessionId = session, Name = "A" },
            new StudyGroup { Id = Guid.NewGuid(), DefenceSessionId = foreignSession, Name = "B" });
        db.Users.AddRange(
            new ApplicationUser { Id = Guid.NewGuid(), UserKind = UserKind.Student, DefenceSessionId = session, StudyGroupId = group },
            new ApplicationUser { Id = Guid.NewGuid(), UserKind = UserKind.Employee, DefenceSessionId = session, StudyGroupId = group },
            new ApplicationUser { Id = Guid.NewGuid(), UserKind = UserKind.Student, DefenceSessionId = foreignSession, StudyGroupId = group });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ChangeTracker.Clear();
        TestDepartmentContext context = new() { CurrentDepartmentId = department };
        Auth auth = new();
        DefenceSessionService service = new(db, new DefenceSessionArchiveService(), new Audit(),
            new CurrentDepartmentResolver(context, auth, db), auth);

        var details = await service.GetDetailsAsync(session, TestContext.Current.CancellationToken);

        Assert.NotNull(details);
        var item = Assert.Single(details.Groups);
        Assert.Equal(group, item.Id);
        Assert.Equal(1, item.StudentCount);
    }

    private sealed class Auth : IDepartmentAuthorizationService
    {
        public Task EnsureSessionInDepartmentAsync(Guid sessionId, Guid departmentId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> IsSuperAdminAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAdminDepartmentIdsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetEmployeeDepartmentIdsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task EnsureDepartmentAdminAccessAsync(Guid userId, Guid departmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task EnsureDepartmentEmployeeAccessAsync(Guid userId, Guid departmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Audit : IAuditLogWriter
    {
        public Task WriteAsync(AuditLogEntry entry, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task WriteCurrentAsync(string entityType, Guid entityId, string action, string? oldValue, string? newValue, Guid? defenceSessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
