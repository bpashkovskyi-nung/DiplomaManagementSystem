using DiplomaManagementSystem.Application.Admin.Students;
using DiplomaManagementSystem.Application.Admin.Students.Dtos;
using DiplomaManagementSystem.Application.Admin.StudyGroups;
using DiplomaManagementSystem.Application.Admin.StudyGroups.Dtos;
using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Admin;

public sealed class StudentAndGroupScopeTests
{
    [Fact]
    public async Task GetAllAsync_StudentsAndSessions_AreScopedToSelectedDepartment()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid department = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid archived = Guid.NewGuid();
        Guid foreign = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        db.DefenceSessions.AddRange(
            new DefenceSession { Id = session, DepartmentId = department, Year = 2026, Status = DefenceSessionStatus.Active },
            new DefenceSession { Id = archived, DepartmentId = department, Year = 2025, Status = DefenceSessionStatus.Archived },
            new DefenceSession { Id = foreign, DepartmentId = Guid.NewGuid(), Year = 2027, Status = DefenceSessionStatus.Active });
        db.StudyGroups.Add(new StudyGroup { Id = group, DefenceSessionId = session, Name = "Group" });
        db.Users.AddRange(
            new ApplicationUser { Id = Guid.NewGuid(), FullName = "Student One", UserKind = UserKind.Student, DefenceSessionId = session, StudyGroupId = group },
            new ApplicationUser { Id = Guid.NewGuid(), FullName = "Old Student", UserKind = UserKind.Student, DefenceSessionId = archived },
            new ApplicationUser { Id = Guid.NewGuid(), FullName = "Foreign Student", UserKind = UserKind.Student, DefenceSessionId = foreign },
            new ApplicationUser { Id = Guid.NewGuid(), FullName = "Employee", UserKind = UserKind.Employee, DefenceSessionId = session });
        await db.SaveChangesAsync();
        var context = WorkflowBoundaryTests.Stub.Make<IDepartmentContext>((method, _) =>
            method.Name == "get_CurrentDepartmentId" ? department : throw new InvalidOperationException(method.Name));
        CurrentDepartmentResolver resolver = new(context, null!, db);
        StudentAdminService service = new(db, null!, null!, null!, resolver);

        var all = await service.GetAllAsync();
        var selected = await service.GetAllAsync(session);
        var options = await service.GetSessionOptionsAsync();

        Assert.Equal(2, all.Count);
        Assert.DoesNotContain(all, item => item.DefenceSessionId == foreign);
        Assert.Equal("Group", Assert.Single(selected).StudyGroupName);
        Assert.Equal(session, Assert.Single(options).Id);
        Assert.Empty(await service.GetAllAsync(foreign));
    }

    [Fact]
    public async Task UpdateAsync_StudentWithForeignSession_RejectsBeforeIdentityMutation()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid department = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Guid foreign = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        db.DefenceSessions.Add(new DefenceSession { Id = foreign, DepartmentId = Guid.NewGuid(), Status = DefenceSessionStatus.Active });
        db.Users.Add(new ApplicationUser { Id = student, FullName = "Original", Email = "original@example.invalid", UserKind = UserKind.Student, DefenceSessionId = session, StudyGroupId = group });
        await db.SaveChangesAsync();
        var context = WorkflowBoundaryTests.Stub.Make<IDepartmentContext>((_, _) => department);
        StudentAdminService service = new(db, null!, null!, null!, new CurrentDepartmentResolver(context, null!, db));

        DomainException error = await Assert.ThrowsAsync<DomainException>(() => service.UpdateAsync(student,
            new StudentFormDto(student, "Changed", "changed@example.invalid", foreign, group)));

        Assert.Contains("кафедр", error.Message);
        Assert.Equal("Original", (await db.Users.FindAsync(student))!.FullName);
    }

    [Fact]
    public async Task UpdateAsync_DuplicateOrInactiveSpecialty_PreservesGroup()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid department = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid specialty = Guid.NewGuid();
        Guid inactive = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        db.DefenceSessions.Add(new DefenceSession { Id = session, DepartmentId = department, Status = DefenceSessionStatus.Active });
        db.Specialties.AddRange(
            new Specialty { Id = specialty, DepartmentId = department, IsActive = true },
            new Specialty { Id = inactive, DepartmentId = department, IsActive = false });
        db.StudyGroups.AddRange(
            new StudyGroup { Id = group, DefenceSessionId = session, SpecialtyId = specialty, Name = "A", StudyForm = "Form" },
            new StudyGroup { Id = Guid.NewGuid(), DefenceSessionId = session, SpecialtyId = specialty, Name = "B" });
        await db.SaveChangesAsync();
        StudyGroupAdminService service = new(db);

        await Assert.ThrowsAsync<DomainException>(() => service.UpdateAsync(group, new StudyGroupFormDto(group, session, " B ", specialty, "Changed")));
        await Assert.ThrowsAsync<DomainException>(() => service.UpdateAsync(group, new StudyGroupFormDto(group, session, "A", inactive, "Changed")));
        StudyGroup actual = (await db.StudyGroups.FindAsync(group))!;
        Assert.Equal("A", actual.Name);
        Assert.Equal("Form", actual.StudyForm);

        await service.UpdateAsync(group, new StudyGroupFormDto(group, session, " A ", specialty, " New Form ", 4));
        Assert.Equal("New Form", actual.StudyForm);
        Assert.Equal(4, actual.Course);
    }
}
