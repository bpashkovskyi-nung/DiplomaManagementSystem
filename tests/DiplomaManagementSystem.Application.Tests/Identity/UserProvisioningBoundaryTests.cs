using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Identity;

public sealed class UserProvisioningBoundaryTests
{
    [Fact]
    public async Task CreateEmployeeAsync_DuplicateEmail_RejectsWithoutCreatingAnotherUser()
    {
        using ProvisioningTestScope scope = new();
        await scope.Seeder("admin@example.invalid").StartAsync(CancellationToken.None);
        ApplicationUser employee = await scope.Provisioning.CreateEmployeeAsync("Employee", "employee@example.invalid");

        Assert.Equal(UserKind.Employee, employee.UserKind);
        Assert.Null(employee.StudyGroupId);
        Assert.True(await scope.Users.IsInRoleAsync(employee, RoleNames.Employee));
        await scope.Provisioning.EnsureEmailAvailableAsync(employee.Email!, employee.Id);
        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            scope.Provisioning.CreateEmployeeAsync("Duplicate", "employee@example.invalid"));
        Assert.True(UserProvisioningMessages.IsEmailAlreadyInUse(error));
        Assert.Equal(2, scope.Db.Users.Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateStudentAsync_GroupFromAnotherSessionOrArchived_Rejects(bool archived)
    {
        using ProvisioningTestScope scope = new();
        Guid session = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        scope.Db.DefenceSessions.Add(new DefenceSession
        {
            Id = session,
            Status = archived ? DefenceSessionStatus.Archived : DefenceSessionStatus.Active
        });
        scope.Db.StudyGroups.Add(new StudyGroup { Id = group, DefenceSessionId = other, Name = "Group" });
        await scope.Db.SaveChangesAsync();

        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            scope.Provisioning.CreateStudentAsync("Student", "student@example.invalid", session, group));

        Assert.Contains(archived ? "archived" : "does not belong", error.Message);
        Assert.Empty(scope.Db.Users);
    }

    [Fact]
    public async Task GetOrCreateStudyGroupByNameAsync_PrefersOldestActiveSpecialtyAndReusesLocalGroup()
    {
        using ProvisioningTestScope scope = new();
        Guid department = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid oldest = Guid.NewGuid();
        scope.Db.DefenceSessions.Add(new DefenceSession { Id = session, DepartmentId = department });
        scope.Db.Specialties.AddRange(
            new Specialty { Id = Guid.NewGuid(), DepartmentId = department, IsActive = false, CreatedAt = DateTimeOffset.UnixEpoch },
            new Specialty { Id = Guid.NewGuid(), DepartmentId = department, IsActive = true, CreatedAt = DateTimeOffset.UnixEpoch.AddDays(2) },
            new Specialty { Id = oldest, DepartmentId = department, IsActive = true, CreatedAt = DateTimeOffset.UnixEpoch.AddDays(1) });
        await scope.Db.SaveChangesAsync();

        StudyGroup first = await scope.Provisioning.GetOrCreateStudyGroupByNameAsync(session, "Group");
        StudyGroup again = await scope.Provisioning.GetOrCreateStudyGroupByNameAsync(session, "Group");

        Assert.Same(first, again);
        Assert.Equal(oldest, first.SpecialtyId);
        Assert.Equal(session, first.DefenceSessionId);
        Assert.Equal("Group", first.Name);
        Assert.Single(scope.Db.StudyGroups.Local);
    }

    [Fact]
    public async Task GetOrCreateStudyGroupByNameAsync_NoActiveSpecialty_RejectsWithoutAddingGroup()
    {
        using ProvisioningTestScope scope = new();
        Guid session = Guid.NewGuid();
        scope.Db.DefenceSessions.Add(new DefenceSession { Id = session, DepartmentId = Guid.NewGuid() });
        await scope.Db.SaveChangesAsync();
        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            scope.Provisioning.GetOrCreateStudyGroupByNameAsync(session, "Group"));
        Assert.Contains("no active specialties", error.Message);
        Assert.Empty(scope.Db.StudyGroups.Local);
    }

    [Fact]
    public async Task StartAsync_ExistingAdmin_AssignsMissingRolesIdempotently()
    {
        using ProvisioningTestScope scope = new();
        ApplicationUser admin = new()
        {
            Id = Guid.NewGuid(),
            UserName = "admin@example.invalid",
            Email = "admin@example.invalid",
            FullName = "Existing",
            UserKind = UserKind.Employee
        };
        Assert.True((await scope.Users.CreateAsync(admin)).Succeeded);
        BootstrapAdminSeeder seeder = scope.Seeder(" ADMIN@example.invalid ");

        await seeder.StartAsync(CancellationToken.None);
        await seeder.StartAsync(CancellationToken.None);
        await seeder.StopAsync(CancellationToken.None);

        Assert.Equal(4, scope.Roles.Roles.Count());
        Assert.Single(scope.Db.Users);
        Assert.Equal("Existing", admin.FullName);
        Assert.True(await scope.Users.IsInRoleAsync(admin, RoleNames.Admin));
        Assert.True(await scope.Users.IsInRoleAsync(admin, RoleNames.SuperAdmin));
    }

    [Fact]
    public async Task StartAsync_NewAdmin_CreatesConfirmedUserAndRoles()
    {
        using ProvisioningTestScope scope = new();
        await scope.Seeder(" ADMIN@example.invalid ").StartAsync(CancellationToken.None);

        ApplicationUser admin = Assert.Single(scope.Db.Users);
        Assert.Equal("admin@example.invalid", admin.Email);
        Assert.Equal(UserKind.Employee, admin.UserKind);
        Assert.True(admin.EmailConfirmed);
        Assert.True(await scope.Users.IsInRoleAsync(admin, RoleNames.Admin));
        Assert.True(await scope.Users.IsInRoleAsync(admin, RoleNames.SuperAdmin));
        Assert.True(await scope.Roles.RoleExistsAsync(RoleNames.Student));
        Assert.True(await scope.Roles.RoleExistsAsync(RoleNames.Employee));
    }
}
