using DiplomaManagementSystem.Application.SuperAdmin.Faculties;
using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.SuperAdmin;

public sealed class FacultyAdminBoundaryTests
{
    [Fact]
    public async Task FacultyLifecycle_NormalizesNamesAndRejectsDuplicates()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        FacultyAdminService service = new(db);

        Guid first = await service.CreateAsync(new FacultyFormDto(null, " First ", " First genitive "));
        Guid second = await service.CreateAsync(new FacultyFormDto(null, "Second", " "));
        await Assert.ThrowsAsync<DomainException>(() => service.CreateAsync(new FacultyFormDto(null, " First ")));
        await Assert.ThrowsAsync<DomainException>(() => service.UpdateAsync(second, new FacultyFormDto(second, "First")));
        await service.UpdateAsync(first, new FacultyFormDto(first, " First ", " "));
        await service.DeactivateAsync(first);

        var form = await service.GetForEditAsync(first);
        Assert.NotNull(form);
        Assert.Null(form.GenitiveName);
        var list = await service.GetAllAsync();
        Assert.Equal(2, list.Count);
        Assert.False(list.Single(item => item.Id == first).IsActive);
        Assert.True(list.Single(item => item.Id == second).IsActive);
        Assert.Null(await service.GetForEditAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<DomainException>(() => service.DeactivateAsync(Guid.NewGuid()));
    }
}
