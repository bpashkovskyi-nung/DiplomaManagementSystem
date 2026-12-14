using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Admin.StudyGroups.Contracts;
using DiplomaManagementSystem.Application.Admin.StudyGroups.Dtos;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class StudyGroupsControllerTests
{
    private static readonly Guid SessionId = Guid.NewGuid();
    private static readonly Guid GroupId = Guid.NewGuid();
    private static readonly Guid SpecialtyId = Guid.NewGuid();

    [Fact]
    public async Task Index_WhenSessionOrDetailsAreMissing_ReturnsNotFound()
    {
        Assert.IsType<NotFoundResult>(await CreateController(new()).Index(SessionId, CancellationToken.None));

        FakeSessionService session = new() { Form = SessionForm() };
        Assert.IsType<NotFoundResult>(await CreateController(new(), session).Index(SessionId, CancellationToken.None));
    }

    [Fact]
    public async Task Index_WithActiveSession_MapsGroupsAndManagementPermission()
    {
        FakeStudyGroupService groups = new()
        {
            Session = new(
                GroupId,
                "КН-26-1",
                2,
                SessionId,
                "2026 — Бакалавр (сем. 1)",
                "123 — Комп'ютерна інженерія",
                "очної форми навчання",
                10),
        };
        FakeSessionService sessions = new()
        {
            Form = SessionForm(),
            Details = new(SessionId, 2026, DefenceSessionType.Bachelor, 1, DefenceSessionStatus.Active, [new(GroupId, "КН-26-1", 2, 10)], 1),
        };

        ViewResult result = Assert.IsType<ViewResult>(
            await CreateController(groups, sessions).Index(SessionId, CancellationToken.None));
        StudyGroupIndexViewModel model = Assert.IsType<StudyGroupIndexViewModel>(result.Model);

        Assert.True(model.CanManage);
        Assert.Single(model.Items);
        Assert.Equal("КН-26-1", model.Items[0].Name);
        Assert.Equal(10, model.Items[0].StudentCount);
    }

    [Fact]
    public async Task Create_ReturnsFormWithSpecialtyOptions()
    {
        FakeSpecialtyService specialties = new()
        {
            Options = [new(SpecialtyId, "123 — Комп'ютерна інженерія")],
        };

        ViewResult result = Assert.IsType<ViewResult>(await CreateController(
            new(), new FakeSessionService { Form = SessionForm() }, specialties).Create(SessionId, CancellationToken.None));
        StudyGroupFormViewModel model = Assert.IsType<StudyGroupFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.Equal(SessionId, model.DefenceSessionId);
        Assert.Collection(model.SpecialtyOptions, option => Assert.Equal(SpecialtyId, option.Id));
    }

    [Fact]
    public async Task Create_WhenValidationFails_RepopulatesSessionLabelAndOptions()
    {
        FakeSpecialtyService specialties = new() { Options = [new(SpecialtyId, "123 — Program")] };
        StudyGroupsController controller = CreateController(
            new(), new FakeSessionService { Form = SessionForm() }, specialties);

        ViewResult result = Assert.IsType<ViewResult>(await controller.Create(
            new StudyGroupFormViewModel { DefenceSessionId = SessionId, Name = string.Empty }, CancellationToken.None));
        StudyGroupFormViewModel model = Assert.IsType<StudyGroupFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.False(controller.ModelState.IsValid);
        Assert.Equal("2026 — Бакалавр (сем. 1)", model.SessionLabel);
        Assert.Single(model.SpecialtyOptions);
    }

    [Fact]
    public async Task Create_WhenServiceRejectsGroup_ReturnsFormWithError()
    {
        FakeStudyGroupService groups = new() { CreateException = new DomainException("Група вже існує") };
        StudyGroupsController controller = CreateController(groups, new FakeSessionService { Form = SessionForm() });

        ViewResult result = Assert.IsType<ViewResult>(await controller.Create(
            new StudyGroupFormViewModel { DefenceSessionId = SessionId, SpecialtyId = SpecialtyId, Name = "КН-26-1" },
            CancellationToken.None));

        Assert.Equal("Form", result.ViewName);
        Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "Група вже існує");
    }

    [Fact]
    public async Task Edit_WhenGroupIsMissing_ReturnsNotFound()
    {
        IActionResult result = await CreateController(new()).Edit(GroupId, CancellationToken.None);
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Edit_WhenSessionLabelIsAbsent_LoadsSessionAndOptions()
    {
        FakeStudyGroupService groups = new()
        {
            Form = new(GroupId, SessionId, "КН-26-1", SpecialtyId, "очної форми навчання", 2),
        };
        FakeSpecialtyService specialties = new() { Options = [new(SpecialtyId, "Program")] };

        ViewResult result = Assert.IsType<ViewResult>(await CreateController(
            groups, new FakeSessionService { Form = SessionForm() }, specialties).Edit(GroupId, CancellationToken.None));
        StudyGroupFormViewModel model = Assert.IsType<StudyGroupFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.Equal(GroupId, model.Id);
        Assert.Equal("КН-26-1", model.Name);
        Assert.Equal("2026 — Бакалавр (сем. 1)", model.SessionLabel);
        Assert.Single(model.SpecialtyOptions);
    }

    [Fact]
    public async Task DeleteConfirmed_WhenGroupIsMissing_ReturnsNotFound()
    {
        Assert.IsType<NotFoundResult>(await CreateController(new()).DeleteConfirmed(GroupId, CancellationToken.None));
    }

    [Fact]
    public async Task DeleteConfirmed_WhenDeletionFails_ReturnsDeleteViewWithDomainError()
    {
        FakeStudyGroupService groups = new()
        {
            DeleteItem = new(GroupId, "КН-26-1", 2, SessionId, "2026 — Бакалавр", "123 — Program", "очної форми навчання", 3),
            DeleteException = new DomainException("Група містить студентів"),
        };
        StudyGroupsController controller = CreateController(groups, new FakeSessionService());

        ViewResult result = Assert.IsType<ViewResult>(await controller.DeleteConfirmed(GroupId, CancellationToken.None));

        Assert.IsType<StudyGroupDeleteViewModel>(result.Model);
        Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "Група містить студентів");
    }

    private static StudyGroupsController CreateController(
        FakeStudyGroupService groups,
        FakeSessionService? sessions = null,
        FakeSpecialtyService? specialties = null)
    {
        DefaultHttpContext httpContext = new();
        return new StudyGroupsController(
            groups,
            specialties ?? new FakeSpecialtyService(),
            sessions ?? new FakeSessionService(),
            new StudyGroupValidator())
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new TestTempDataProvider()),
        };
    }

    private static DefenceSessionFormDto SessionForm() => new(SessionId, 2026, DefenceSessionType.Bachelor, 1);

    private sealed class FakeStudyGroupService : IStudyGroupAdminService
    {
        public StudyGroupListItemDto? Session { get; init; }
        public StudyGroupFormDto? Form { get; init; }
        public StudyGroupListItemDto? DeleteItem { get; init; }
        public Exception? CreateException { get; init; }
        public Exception? DeleteException { get; init; }
        public Task<IReadOnlyList<StudyGroupListItemDto>> GetAllAsync(Guid defenceSessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StudyGroupListItemDto>>(Session is null ? [] : [Session]);
        public Task<StudyGroupFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Form);
        public Task<StudyGroupListItemDto?> GetListItemAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(DeleteItem);
        public Task<Guid> CreateAsync(StudyGroupFormDto dto, CancellationToken cancellationToken = default) =>
            CreateException is null ? Task.FromResult(Guid.NewGuid()) : throw CreateException;
        public Task UpdateAsync(Guid id, StudyGroupFormDto dto, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            DeleteException is null ? Task.CompletedTask : throw DeleteException;
    }

    private sealed class FakeSessionService : IDefenceSessionService
    {
        public DefenceSessionFormDto? Form { get; init; }
        public DefenceSessionDetailsDto? Details { get; init; }
        public Task<IReadOnlyList<DefenceSessionListItemDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DefenceSessionListItemDto>>([]);
        public Task<DefenceSessionFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Form);
        public Task<DefenceSessionDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Details);
        public Task<Guid> CreateAsync(DefenceSessionFormDto form, CancellationToken cancellationToken = default) => Task.FromResult(Guid.NewGuid());
        public Task UpdateAsync(Guid id, DefenceSessionFormDto form, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ArchiveAsync(Guid id, Guid performedById, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeSpecialtyService : ISpecialtyAdminService
    {
        public IReadOnlyList<SpecialtyOptionDto> Options { get; init; } = [];
        public Task<IReadOnlyList<SpecialtyListItemDto>> GetByDepartmentAsync(Guid departmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SpecialtyListItemDto>>([]);
        public Task<IReadOnlyList<SpecialtyOptionDto>> GetActiveOptionsForDepartmentAsync(Guid departmentId, CancellationToken cancellationToken = default) => Task.FromResult(Options);
        public Task<IReadOnlyList<SpecialtyOptionDto>> GetActiveOptionsForSessionAsync(Guid defenceSessionId, CancellationToken cancellationToken = default) => Task.FromResult(Options);
        public Task<SpecialtyListItemDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<SpecialtyListItemDto?>(null);
        public Task<SpecialtyFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<SpecialtyFormDto?>(null);
        public Task<Guid> CreateAsync(SpecialtyFormDto form, CancellationToken cancellationToken = default) => Task.FromResult(Guid.NewGuid());
        public Task UpdateAsync(Guid id, SpecialtyFormDto form, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StudyGroupValidator : AbstractValidator<StudyGroupFormDto>
    {
        public StudyGroupValidator() => RuleFor(dto => dto.Name).NotEmpty().WithMessage("Назва обов'язкова.");
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        private readonly Dictionary<string, object?> _data = [];
        public IDictionary<string, object?> LoadTempData(HttpContext context) => _data;
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
    }
}
