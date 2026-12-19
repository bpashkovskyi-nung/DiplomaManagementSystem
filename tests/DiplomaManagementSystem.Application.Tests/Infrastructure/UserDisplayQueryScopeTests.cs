using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Infrastructure;

public sealed class UserDisplayQueryScopeTests
{
    [Fact]
    public async Task StudentDisplays_MissingGroupsAndUnknownUsers_ReturnsOnlyKnownStudents()
    {
        using ApplicationDbContext db = CreateContext();
        StudyGroup group = new() { Id = Guid.NewGuid(), Name = "Group A" };
        ApplicationUser student = new() { Id = Guid.NewGuid(), FullName = "Student A", StudyGroupId = group.Id };
        ApplicationUser unassigned = new() { Id = Guid.NewGuid(), FullName = "Student B" };
        db.StudyGroups.Add(group);
        db.Users.AddRange(student, unassigned);
        await db.SaveChangesAsync();
        UserDisplayQueries queries = new(db);

        var displays = await queries.LoadStudentDisplaysAsync([student.Id, unassigned.Id, Guid.NewGuid()]);
        Assert.Equal(2, displays.Count);
        Assert.Equal("Group A", displays[student.Id].GroupName);
        Assert.Equal("—", displays[unassigned.Id].GroupName);
        Assert.Null(await queries.GetStudentStorageContextAsync(unassigned.Id));
        Assert.Equal(group.Id, (await queries.GetStudentStorageContextAsync(student.Id))?.StudyGroupId);
        Assert.Empty(await queries.LoadStudentDisplaysAsync([]));
    }

    [Fact]
    public async Task IsActiveDepartmentEmployee_RejectsInactiveAndOtherDepartment()
    {
        using ApplicationDbContext db = CreateContext();
        Guid department = Guid.NewGuid();
        Guid employee = Guid.NewGuid();
        Guid inactive = Guid.NewGuid();
        db.DepartmentEmployees.AddRange(
            new DepartmentEmployee { Id = Guid.NewGuid(), DepartmentId = department, UserId = employee, IsActive = true },
            new DepartmentEmployee { Id = Guid.NewGuid(), DepartmentId = department, UserId = inactive, IsActive = false });
        await db.SaveChangesAsync();
        UserDisplayQueries queries = new(db);

        Assert.True(await queries.IsActiveDepartmentEmployeeAsync(employee, department));
        Assert.False(await queries.IsActiveDepartmentEmployeeAsync(employee, Guid.NewGuid()));
        Assert.False(await queries.IsActiveDepartmentEmployeeAsync(inactive, department));
    }

    private static ApplicationDbContext CreateContext() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
}
