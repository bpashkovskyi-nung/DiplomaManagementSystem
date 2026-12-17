using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Dtos;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Controllers;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.SuperAdmin;

public sealed class DepartmentsControllerTests
{
    [Fact]
    public async Task Index_WithoutFaculty_RedirectsToFacultySelection()
    {
        DepartmentsController controller = CreateController(new FacultyService());

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Index(null, CancellationToken.None));

        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Faculties", result.ControllerName);
    }

    [Fact]
    public async Task Index_WhenFacultyDoesNotExist_ReturnsNotFound()
    {
        FacultyService facultyService = new();
        Guid facultyId = Guid.NewGuid();

        IActionResult result = await CreateController(facultyService).Index(facultyId, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
        Assert.Equal(facultyId, facultyService.LastId);
    }

    [Fact]
    public async Task Create_WhenFacultyDoesNotExist_ReturnsNotFound()
    {
        FacultyService facultyService = new();
        Guid facultyId = Guid.NewGuid();

        IActionResult result = await CreateController(facultyService).Create(facultyId, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
        Assert.Equal(facultyId, facultyService.LastId);
    }

    private static DepartmentsController CreateController(IFacultyAdminService facultyService) =>
        new(null!, null!, facultyService, null!, null!, null!);

    private sealed class FacultyService : IFacultyAdminService
    {
        public Guid? LastId { get; private set; }

        public Task<FacultyFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default)
        {
            LastId = id;
            return Task.FromResult<FacultyFormDto?>(null);
        }

        public Task<IReadOnlyList<FacultyListItemDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Guid> CreateAsync(FacultyFormDto form, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task UpdateAsync(Guid id, FacultyFormDto form, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
