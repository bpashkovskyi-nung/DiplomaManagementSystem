using DiplomaManagementSystem.Application.Admin.StudyGroups;
using DiplomaManagementSystem.Application.Admin.StudyGroups.Dtos;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Admin;

public sealed class StudyGroupReadBoundaryTests
{
    [Fact]
    public async Task GetAllAsync_CountsOnlyStudentsAndHandlesMissingSpecialty()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid session = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        db.DefenceSessions.Add(new DefenceSession { Id = session, Year = 2026 });
        db.StudyGroups.Add(new StudyGroup { Id = group, DefenceSessionId = session, Name = "Group", SpecialtyId = Guid.NewGuid() });
        db.Users.AddRange(
            new ApplicationUser { Id = Guid.NewGuid(), UserKind = UserKind.Student, StudyGroupId = group },
            new ApplicationUser { Id = Guid.NewGuid(), UserKind = UserKind.Employee, StudyGroupId = group },
            new ApplicationUser { Id = Guid.NewGuid(), UserKind = UserKind.Student, StudyGroupId = Guid.NewGuid() });
        await db.SaveChangesAsync();
        StudyGroupAdminService service = new(db);

        StudyGroupListItemDto item = Assert.Single(await service.GetAllAsync(session));
        Assert.Equal(1, item.StudentCount);
        Assert.Equal("—", item.SpecialtyLabel);
        Assert.Equal(item, await service.GetListItemAsync(group));
    }

    [Fact]
    public async Task GetAllAsync_UnknownSession_RejectsAndMissingItemsReturnNull()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        StudyGroupAdminService service = new(db);
        await Assert.ThrowsAsync<DomainException>(() => service.GetAllAsync(Guid.NewGuid()));
        Assert.Null(await service.GetListItemAsync(Guid.NewGuid()));
        Assert.Null(await service.GetForEditAsync(Guid.NewGuid()));
    }
}
