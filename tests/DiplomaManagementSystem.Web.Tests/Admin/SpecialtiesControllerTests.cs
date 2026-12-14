using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class SpecialtiesControllerTests
{
    private static readonly Guid DepartmentId = Guid.Parse("3eb6df15-9ca3-4c95-8532-aed26a6d3d81");
    private static readonly Guid SpecialtyId = Guid.Parse("f0ca9ef7-ec16-4dbe-885f-557a530b5783");

    [Fact]
    public async Task Index_WithoutDepartment_RedirectsToDepartmentSelection()
    {
        SpecialtiesController controller = CreateController(new FakeSpecialtyAdminService(), null);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Index(CancellationToken.None));

        Assert.Equal("Select", result.ActionName);
        Assert.Equal("Department", result.ControllerName);
    }

    [Fact]
    public async Task Index_WithDepartment_MapsSpecialtiesToViewModel()
    {
        FakeSpecialtyAdminService service = new()
        {
            Items = [new(SpecialtyId, "123", "Комп'ютерна інженерія", true, 4, DateTimeOffset.UnixEpoch)],
        };
        SpecialtiesController controller = CreateController(service, DepartmentId);

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None));
        SpecialtyIndexViewModel model = Assert.IsType<SpecialtyIndexViewModel>(result.Model);

        Assert.Collection(model.Items, item =>
        {
            Assert.Equal(SpecialtyId, item.Id);
            Assert.Equal("123", item.Code);
            Assert.Equal("Комп'ютерна інженерія", item.Name);
            Assert.True(item.IsActive);
            Assert.Equal(4, item.StudyGroupCount);
        });
        Assert.Equal(DepartmentId, service.LastDepartmentId);
    }

    [Fact]
    public async Task Details_WhenSpecialtyIsOutsideCurrentDepartment_ReturnsNotFound()
    {
        FakeSpecialtyAdminService service = new()
        {
            Item = new(SpecialtyId, "123", "Назва", true, 0, DateTimeOffset.UnixEpoch),
            Form = new(SpecialtyId, Guid.NewGuid(), "123", "Назва", "Освітня програма"),
        };

        IActionResult result = await CreateController(service, DepartmentId).Details(SpecialtyId, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Details_WhenSpecialtyBelongsToDepartment_ReturnsCombinedDetails()
    {
        FakeSpecialtyAdminService service = new()
        {
            Item = new(SpecialtyId, "123", "Назва", false, 2, DateTimeOffset.UnixEpoch),
            Form = new(SpecialtyId, DepartmentId, "123", "Назва", "Програма"),
        };

        ViewResult result = Assert.IsType<ViewResult>(
            await CreateController(service, DepartmentId).Details(SpecialtyId, CancellationToken.None));
        SpecialtyDetailsViewModel model = Assert.IsType<SpecialtyDetailsViewModel>(result.Model);

        Assert.Equal("Програма", model.EducationalProgram);
        Assert.False(model.IsActive);
        Assert.Equal(2, model.StudyGroupCount);
    }

    [Fact]
    public void Create_WithoutDepartment_RedirectsToDepartmentSelection()
    {
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            CreateController(new FakeSpecialtyAdminService(), null).Create());

        Assert.Equal("Select", result.ActionName);
        Assert.Equal("Department", result.ControllerName);
    }

    [Fact]
    public void Create_WithDepartment_ReturnsFormForCurrentDepartment()
    {
        ViewResult result = Assert.IsType<ViewResult>(CreateController(new FakeSpecialtyAdminService(), DepartmentId).Create());
        SpecialtyFormViewModel model = Assert.IsType<SpecialtyFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.Equal(DepartmentId, model.DepartmentId);
    }

    [Fact]
    public async Task Create_WhenModelIsInvalid_ReturnsFormWithoutCallingService()
    {
        FakeSpecialtyAdminService service = new();
        SpecialtiesController controller = CreateController(service, DepartmentId);
        controller.ModelState.AddModelError(nameof(SpecialtyFormViewModel.Code), "Invalid code");

        ViewResult result = Assert.IsType<ViewResult>(
            await controller.Create(new SpecialtyFormViewModel { Code = "bad", Name = "Name" }, CancellationToken.None));

        Assert.Equal("Form", result.ViewName);
        Assert.Null(service.CreatedForm);
    }

    [Fact]
    public async Task Create_WhenServiceSucceeds_UsesCurrentDepartmentAndRedirectsToDetails()
    {
        FakeSpecialtyAdminService service = new() { CreatedId = SpecialtyId };
        SpecialtiesController controller = CreateController(service, DepartmentId);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Create(new SpecialtyFormViewModel
            {
                DepartmentId = Guid.NewGuid(),
                Code = "123",
                Name = "Назва",
                EducationalProgram = "Програма",
            }, CancellationToken.None));

        Assert.Equal(nameof(SpecialtiesController.Details), result.ActionName);
        Assert.Equal(SpecialtyId, result.RouteValues!["id"]);
        Assert.Equal(DepartmentId, service.CreatedForm!.DepartmentId);
        Assert.Equal("Спеціальність додано.", controller.TempData["Success"]);
    }

    [Fact]
    public async Task Create_WhenServiceRejectsForm_ReturnsFormWithDomainError()
    {
        FakeSpecialtyAdminService service = new() { CreateException = new DomainException("Код уже існує") };
        SpecialtiesController controller = CreateController(service, DepartmentId);

        ViewResult result = Assert.IsType<ViewResult>(
            await controller.Create(new SpecialtyFormViewModel { Code = "123", Name = "Назва" }, CancellationToken.None));

        Assert.Equal("Form", result.ViewName);
        Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "Код уже існує");
    }

    [Fact]
    public async Task Edit_WhenSpecialtyIsOutsideDepartment_ReturnsNotFound()
    {
        FakeSpecialtyAdminService service = new()
        {
            Form = new(SpecialtyId, Guid.NewGuid(), "123", "Назва"),
        };

        IActionResult result = await CreateController(service, DepartmentId).Edit(SpecialtyId, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Edit_WhenSpecialtyBelongsToDepartment_ReturnsForm()
    {
        FakeSpecialtyAdminService service = new()
        {
            Form = new(SpecialtyId, DepartmentId, "123", "Назва", "Програма"),
        };

        ViewResult result = Assert.IsType<ViewResult>(
            await CreateController(service, DepartmentId).Edit(SpecialtyId, CancellationToken.None));
        SpecialtyFormViewModel model = Assert.IsType<SpecialtyFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.Equal(SpecialtyId, model.Id);
        Assert.Equal("Програма", model.EducationalProgram);
    }

    [Fact]
    public async Task EditPost_WhenSpecialtyIsMissing_ReturnsNotFound()
    {
        FakeSpecialtyAdminService service = new();

        IActionResult result = await CreateController(service, DepartmentId).Edit(
            SpecialtyId,
            new SpecialtyFormViewModel { Code = "123", Name = "Назва" },
            CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task EditPost_WhenServiceSucceeds_UpdatesAndRedirects()
    {
        FakeSpecialtyAdminService service = new()
        {
            Form = new(SpecialtyId, DepartmentId, "123", "Стара назва"),
        };
        SpecialtiesController controller = CreateController(service, DepartmentId);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Edit(SpecialtyId, new SpecialtyFormViewModel { Code = "124", Name = "Нова назва" }, CancellationToken.None));

        Assert.Equal(nameof(SpecialtiesController.Details), result.ActionName);
        Assert.Equal("Нова назва", service.UpdatedForm!.Name);
        Assert.Equal("Спеціальність оновлено.", controller.TempData["Success"]);
    }

    [Fact]
    public async Task EditPost_WhenServiceRejectsUpdate_ReturnsFormWithError()
    {
        FakeSpecialtyAdminService service = new()
        {
            Form = new(SpecialtyId, DepartmentId, "123", "Назва"),
            UpdateException = new DomainException("Не можна змінити код"),
        };
        SpecialtiesController controller = CreateController(service, DepartmentId);

        ViewResult result = Assert.IsType<ViewResult>(
            await controller.Edit(SpecialtyId, new SpecialtyFormViewModel { Code = "124", Name = "Назва" }, CancellationToken.None));

        Assert.Equal("Form", result.ViewName);
        Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "Не можна змінити код");
    }

    [Fact]
    public async Task Delete_WhenSpecialtyExists_ReturnsDetailsForConfirmation()
    {
        FakeSpecialtyAdminService service = new()
        {
            Item = new(SpecialtyId, "123", "Назва", true, 0, DateTimeOffset.UnixEpoch),
            Form = new(SpecialtyId, DepartmentId, "123", "Назва"),
        };

        ViewResult result = Assert.IsType<ViewResult>(
            await CreateController(service, DepartmentId).Delete(SpecialtyId, CancellationToken.None));

        Assert.Equal(SpecialtyId, Assert.IsType<SpecialtyDetailsViewModel>(result.Model).Id);
    }

    [Fact]
    public async Task DeleteConfirmed_WhenDeleteSucceeds_ReturnsToIndex()
    {
        FakeSpecialtyAdminService service = new()
        {
            Item = new(SpecialtyId, "123", "Назва", true, 0, DateTimeOffset.UnixEpoch),
            Form = new(SpecialtyId, DepartmentId, "123", "Назва"),
        };
        SpecialtiesController controller = CreateController(service, DepartmentId);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.DeleteConfirmed(SpecialtyId, CancellationToken.None));

        Assert.Equal(nameof(SpecialtiesController.Index), result.ActionName);
        Assert.True(service.DeleteCalled);
        Assert.Equal("Спеціальність видалено.", controller.TempData["Success"]);
    }

    [Fact]
    public async Task DeleteConfirmed_WhenDeleteIsRejected_ReturnsToDetailsWithError()
    {
        FakeSpecialtyAdminService service = new()
        {
            Item = new(SpecialtyId, "123", "Назва", true, 0, DateTimeOffset.UnixEpoch),
            Form = new(SpecialtyId, DepartmentId, "123", "Назва"),
            DeleteException = new DomainException("Спеціальність використовується"),
        };
        SpecialtiesController controller = CreateController(service, DepartmentId);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.DeleteConfirmed(SpecialtyId, CancellationToken.None));

        Assert.Equal(nameof(SpecialtiesController.Details), result.ActionName);
        Assert.Equal("Спеціальність використовується", controller.TempData["Error"]);
    }

    private static SpecialtiesController CreateController(FakeSpecialtyAdminService service, Guid? departmentId)
    {
        DefaultHttpContext httpContext = new();
        return new SpecialtiesController(service, new FakeDepartmentContext(departmentId), new FakeDefenceSessionService())
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new TestTempDataProvider()),
        };
    }

    private sealed class FakeSpecialtyAdminService : ISpecialtyAdminService
    {
        public IReadOnlyList<SpecialtyListItemDto> Items { get; init; } = [];
        public SpecialtyListItemDto? Item { get; init; }
        public SpecialtyFormDto? Form { get; init; }
        public Guid CreatedId { get; init; } = Guid.NewGuid();
        public Guid? LastDepartmentId { get; private set; }
        public SpecialtyFormDto? CreatedForm { get; private set; }
        public SpecialtyFormDto? UpdatedForm { get; private set; }
        public Exception? CreateException { get; init; }
        public Exception? UpdateException { get; init; }
        public Exception? DeleteException { get; init; }
        public bool DeleteCalled { get; private set; }

        public Task<IReadOnlyList<SpecialtyListItemDto>> GetByDepartmentAsync(Guid departmentId, CancellationToken cancellationToken = default)
        {
            LastDepartmentId = departmentId;
            return Task.FromResult(Items);
        }

        public Task<IReadOnlyList<SpecialtyOptionDto>> GetActiveOptionsForDepartmentAsync(Guid departmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SpecialtyOptionDto>>([]);

        public Task<IReadOnlyList<SpecialtyOptionDto>> GetActiveOptionsForSessionAsync(Guid defenceSessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SpecialtyOptionDto>>([]);

        public Task<SpecialtyListItemDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Item);

        public Task<SpecialtyFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Form);

        public Task<Guid> CreateAsync(SpecialtyFormDto form, CancellationToken cancellationToken = default)
        {
            if (CreateException is not null) { throw CreateException; }
            CreatedForm = form;
            return Task.FromResult(CreatedId);
        }

        public Task UpdateAsync(Guid id, SpecialtyFormDto form, CancellationToken cancellationToken = default)
        {
            if (UpdateException is not null) { throw UpdateException; }
            UpdatedForm = form;
            return Task.CompletedTask;
        }

        public Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            if (DeleteException is not null) { throw DeleteException; }
            DeleteCalled = true;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeDepartmentContext(Guid? departmentId) : IDepartmentContext
    {
        public Guid? CurrentDepartmentId => departmentId;
        public bool IsSuperAdminImpersonating => false;
    }

    private sealed class FakeDefenceSessionService : IDefenceSessionService
    {
        public Task<IReadOnlyList<DefenceSessionListItemDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DefenceSessionListItemDto>>([]);
        public Task<DefenceSessionDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DefenceSessionDetailsDto?>(null);
        public Task<DefenceSessionFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DefenceSessionFormDto?>(null);
        public Task<Guid> CreateAsync(DefenceSessionFormDto form, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.NewGuid());
        public Task UpdateAsync(Guid id, DefenceSessionFormDto form, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ArchiveAsync(Guid id, Guid performedById, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        private readonly Dictionary<string, object?> _data = [];
        public IDictionary<string, object?> LoadTempData(HttpContext context) => _data;
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
    }
}
