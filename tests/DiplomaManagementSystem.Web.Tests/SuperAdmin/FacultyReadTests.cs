using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Dtos;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Controllers;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Models;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.SuperAdmin;

public sealed class FacultyReadTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Edit_WhenFacultyLookupReturnsResult_MapsFormOrReturnsNotFound(bool exists)
    {
        Guid id = Guid.NewGuid();
        FacultyService service = new() { Form = exists ? new(id, "Факультет", "Факультету") : null };
        FacultiesController controller = new(service);

        IActionResult result = await controller.Edit(id, CancellationToken.None);

        Assert.Equal(id, service.Requested);
        if (!exists)
        {
            Assert.IsType<NotFoundResult>(result);
            return;
        }

        ViewResult view = Assert.IsType<ViewResult>(result);
        Assert.Equal("Form", view.ViewName);
        FacultyFormViewModel model = Assert.IsType<FacultyFormViewModel>(view.Model);
        Assert.Equal(id, model.Id);
        Assert.Equal("Факультет", model.Name);
        Assert.Equal("Факультету", model.GenitiveName);
    }

    [Fact]
    public async Task Index_MapsFacultyListWithoutDroppingInactiveItems()
    {
        Guid id = Guid.NewGuid();
        FacultyService service = new()
        {
            Items = [new(id, "Факультет", false, 3, DateTimeOffset.UnixEpoch)],
        };

        ViewResult view = Assert.IsType<ViewResult>(await new FacultiesController(service).Index(CancellationToken.None));
        FacultyListViewModel model = Assert.IsType<FacultyListViewModel>(view.Model);
        var item = Assert.Single(model.Items);
        Assert.Equal(id, item.Id);
        Assert.False(item.IsActive);
        Assert.Equal(3, item.DepartmentCount);
    }

    private sealed class FacultyService : IFacultyAdminService
    {
        public FacultyFormDto? Form { get; init; }
        public IReadOnlyList<FacultyListItemDto> Items { get; init; } = [];
        public Guid? Requested { get; private set; }
        public Task<IReadOnlyList<FacultyListItemDto>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult(Items);
        public Task<FacultyFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default)
        {
            Requested = id;
            return Task.FromResult(Form);
        }
        public Task<Guid> CreateAsync(FacultyFormDto form, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task UpdateAsync(Guid id, FacultyFormDto form, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
