using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Admin.Students.Contracts;
using DiplomaManagementSystem.Application.Admin.Students.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Tests.Support;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class StudentsControllerTests
{
    [Fact]
    public async Task Index_WithoutSession_RedirectsWithInfo()
    {
        StudentsController controller = CreateController(new(), new());

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Index(null, cancellationToken: CancellationToken.None));

        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Home", result.ControllerName);
        Assert.Equal("Оберіть сесію захисту, щоб керувати студентами.", controller.TempData["Info"]);
    }

    [Fact]
    public async Task Index_WhenGroupIsSelected_FiltersAndMapsStudents()
    {
        Guid sessionId = Guid.NewGuid();
        Guid selectedGroupId = Guid.NewGuid();
        Guid otherGroupId = Guid.NewGuid();
        Guid selectedStudentId = Guid.NewGuid();
        FakeStudentAdminService students = new()
        {
            Items =
            [
                new StudentListItemDto(selectedStudentId, "Студент A", "a@example.invalid", sessionId, "Сесія", selectedGroupId, "Група A", DateTimeOffset.UnixEpoch),
                new StudentListItemDto(Guid.NewGuid(), "Студент B", "b@example.invalid", sessionId, "Сесія", otherGroupId, "Група B", DateTimeOffset.UnixEpoch),
            ],
            Groups = [new StudentGroupOptionDto(selectedGroupId, "Група A"), new StudentGroupOptionDto(otherGroupId, "Група B")],
        };
        FakeDefenceSessionService sessions = new() { EditForm = new(sessionId, 2026, DefenceSessionType.Bachelor, 1) };

        ViewResult result = Assert.IsType<ViewResult>(
            await CreateController(students, sessions).Index(sessionId, selectedGroupId, CancellationToken.None));
        StudentListViewModel model = Assert.IsType<StudentListViewModel>(result.Model);

        Assert.Equal("2026 — Бакалавр (сем. 1)", model.SessionLabel);
        Assert.Equal(selectedGroupId, model.StudyGroupId);
        Assert.Collection(model.Items, item =>
        {
            Assert.Equal(selectedStudentId, item.Id);
            Assert.Equal("Студент A", item.FullName);
            Assert.Equal("Група A", item.StudyGroupName);
        });
        Assert.Equal(2, model.StudyGroupOptions.Count);
        Assert.True(model.StudyGroupOptions[0].Selected);
    }

    [Fact]
    public async Task Index_WhenSessionDoesNotExist_ReturnsNotFound()
    {
        NotFoundResult result = Assert.IsType<NotFoundResult>(
            await CreateController(new(), new()).Index(Guid.NewGuid(), cancellationToken: CancellationToken.None));

        Assert.NotNull(result);
    }

    [Fact]
    public async Task CreateGet_WhenSessionExists_BuildsGroupChoices()
    {
        Guid sessionId = Guid.NewGuid();
        Guid groupId = Guid.NewGuid();
        FakeStudentAdminService students = new() { Groups = [new StudentGroupOptionDto(groupId, "КН-26-1")] };
        FakeDefenceSessionService sessions = new()
        {
            EditForm = new(sessionId, 2026, DefenceSessionType.Bachelor, 1),
        };

        ViewResult result = Assert.IsType<ViewResult>(
            await CreateController(students, sessions).Create(sessionId, CancellationToken.None));
        StudentFormViewModel model = Assert.IsType<StudentFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.Equal(sessionId, model.DefenceSessionId);
        Assert.Equal(DefenceSessionType.Bachelor, model.SessionType);
        Assert.Equal(groupId.ToString(), Assert.Single(model.StudyGroups).Value);
    }

    [Fact]
    public async Task CreatePost_WhenServiceRejects_RedisplaysFormWithGroupChoices()
    {
        Guid sessionId = Guid.NewGuid();
        Guid groupId = Guid.NewGuid();
        FakeStudentAdminService students = new()
        {
            Groups = [new StudentGroupOptionDto(groupId, "КН-26-1")],
            CreateError = new DomainException("Email already exists."),
        };
        FakeDefenceSessionService sessions = new()
        {
            EditForm = new(sessionId, 2026, DefenceSessionType.Bachelor, 1),
        };
        StudentsController controller = CreateController(students, sessions);

        ViewResult result = Assert.IsType<ViewResult>(await controller.Create(
            new StudentFormViewModel
            {
                FullName = "Студент",
                Email = "student@example.invalid",
                DefenceSessionId = sessionId,
                StudyGroupId = groupId,
            },
            CancellationToken.None));
        StudentFormViewModel model = Assert.IsType<StudentFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.Equal("Email already exists.", Assert.Single(controller.ModelState[string.Empty]!.Errors).ErrorMessage);
        Assert.Equal(groupId.ToString(), Assert.Single(model.StudyGroups).Value);
        Assert.Equal(sessionId, students.LastCreate!.DefenceSessionId);
    }

    [Fact]
    public async Task EditGet_WhenSessionLabelIsMissing_LoadsSessionAndGroupChoices()
    {
        Guid studentId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        Guid groupId = Guid.NewGuid();
        FakeStudentAdminService students = new()
        {
            EditForm = new(studentId, "Студент", "student@example.invalid", sessionId, groupId),
            Groups = [new StudentGroupOptionDto(groupId, "КН-26-1")],
        };
        FakeDefenceSessionService sessions = new()
        {
            EditForm = new(sessionId, 2026, DefenceSessionType.Bachelor, 1),
        };

        ViewResult result = Assert.IsType<ViewResult>(
            await CreateController(students, sessions).Edit(studentId, CancellationToken.None));
        StudentFormViewModel model = Assert.IsType<StudentFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.Equal(studentId, model.Id);
        Assert.Equal("2026 — Бакалавр (сем. 1)", model.SessionLabel);
        Assert.Equal(DefenceSessionType.Bachelor, model.SessionType);
        Assert.Equal(groupId.ToString(), Assert.Single(model.StudyGroups).Value);
    }

    [Fact]
    public async Task EditGet_WhenStudentIsMissing_ReturnsNotFound()
    {
        NotFoundResult result = Assert.IsType<NotFoundResult>(
            await CreateController(new(), new()).Edit(Guid.NewGuid(), CancellationToken.None));

        Assert.NotNull(result);
    }

    [Fact]
    public async Task EditPost_WhenServiceRejects_RedisplaysFormWithError()
    {
        Guid studentId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        Guid groupId = Guid.NewGuid();
        FakeStudentAdminService students = new()
        {
            Groups = [new StudentGroupOptionDto(groupId, "КН-26-1")],
            UpdateError = new DomainException("Student update rejected."),
        };
        FakeDefenceSessionService sessions = new()
        {
            EditForm = new(sessionId, 2026, DefenceSessionType.Bachelor, 1),
        };
        StudentsController controller = CreateController(students, sessions);

        ViewResult result = Assert.IsType<ViewResult>(await controller.Edit(
            studentId,
            new StudentFormViewModel
            {
                FullName = "Студент",
                Email = "student@example.invalid",
                DefenceSessionId = sessionId,
                StudyGroupId = groupId,
            },
            CancellationToken.None));
        StudentFormViewModel model = Assert.IsType<StudentFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.Equal(studentId, model.Id);
        Assert.Equal("Студент", model.FullName);
        Assert.Equal("student@example.invalid", model.Email);
        Assert.Equal(sessionId, model.DefenceSessionId);
        Assert.Equal(groupId, model.StudyGroupId);
        Assert.Equal(groupId.ToString(), Assert.Single(model.StudyGroups).Value);
        Assert.True(model.StudyGroups[0].Selected);
        Assert.Equal("Student update rejected.", Assert.Single(controller.ModelState[string.Empty]!.Errors).ErrorMessage);
        Assert.Equal(studentId, students.LastUpdatedId);
    }

    [Fact]
    public async Task Details_WhenStudentExists_MapsDiplomaState()
    {
        Guid studentId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        Guid diplomaId = Guid.NewGuid();
        FakeStudentAdminService students = new()
        {
            Details = new StudentDetailsDto(
                studentId,
                "Студент",
                "student@example.invalid",
                sessionId,
                DefenceSessionType.Bachelor,
                "Сесія 2026",
                Guid.NewGuid(),
                "КН-26-1",
                true,
                DateTimeOffset.UnixEpoch,
                diplomaId),
        };

        ViewResult result = Assert.IsType<ViewResult>(
            await CreateController(students, new()).Details(studentId, CancellationToken.None));
        StudentDetailsViewModel model = Assert.IsType<StudentDetailsViewModel>(result.Model);

        Assert.Equal(studentId, model.Id);
        Assert.True(model.HasDiploma);
        Assert.Equal(diplomaId, model.DiplomaId);
        Assert.Equal("КН-26-1", model.StudyGroupName);
    }

    [Fact]
    public async Task Details_WhenStudentIsMissing_ReturnsNotFound()
    {
        NotFoundResult result = Assert.IsType<NotFoundResult>(
            await CreateController(new(), new()).Details(Guid.NewGuid(), CancellationToken.None));

        Assert.NotNull(result);
    }

    [Fact]
    public async Task DeleteGet_WhenStudentIsMissing_ReturnsNotFound()
    {
        NotFoundResult result = Assert.IsType<NotFoundResult>(
            await CreateController(new(), new()).Delete(Guid.NewGuid(), CancellationToken.None));

        Assert.NotNull(result);
    }

    [Fact]
    public async Task DeleteConfirmed_WhenDeletionFails_RedisplaysDetailsAndError()
    {
        Guid studentId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        FakeStudentAdminService students = new()
        {
            Details = new StudentDetailsDto(
                studentId,
                "Студент",
                "student@example.invalid",
                sessionId,
                DefenceSessionType.Bachelor,
                "Сесія 2026",
                Guid.NewGuid(),
                "КН-26-1",
                true,
                DateTimeOffset.UnixEpoch),
            DeleteError = new DomainException("Student has a diploma."),
        };
        StudentsController controller = CreateController(students, new());

        ViewResult result = Assert.IsType<ViewResult>(await controller.DeleteConfirmed(studentId, CancellationToken.None));
        StudentDeleteViewModel model = Assert.IsType<StudentDeleteViewModel>(result.Model);

        Assert.Equal(studentId, model.Id);
        Assert.True(model.HasDiploma);
        Assert.Equal("Student has a diploma.", Assert.Single(controller.ModelState[string.Empty]!.Errors).ErrorMessage);
    }

    [Fact]
    public async Task DeleteConfirmed_WhenStudentDisappearsAfterFailure_ReturnsNotFound()
    {
        FakeStudentAdminService students = new() { DeleteError = new DomainException("Student was removed.") };

        NotFoundResult result = Assert.IsType<NotFoundResult>(
            await CreateController(students, new()).DeleteConfirmed(Guid.NewGuid(), CancellationToken.None));

        Assert.NotNull(result);
    }

    [Fact]
    public async Task DeleteConfirmed_WhenDeletionSucceeds_RedirectsToSessionList()
    {
        Guid studentId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        FakeStudentAdminService students = new()
        {
            Details = new StudentDetailsDto(
                studentId,
                "Студент",
                "student@example.invalid",
                sessionId,
                DefenceSessionType.Bachelor,
                "Сесія 2026",
                Guid.NewGuid(),
                "КН-26-1",
                false,
                DateTimeOffset.UnixEpoch),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await CreateController(students, new()).DeleteConfirmed(studentId, CancellationToken.None));

        Assert.Equal(nameof(StudentsController.Index), result.ActionName);
        Assert.Equal(sessionId, result.RouteValues!["defenceSessionId"]);
        Assert.Equal(studentId, students.LastDeletedId);
    }

    private static StudentsController CreateController(
        FakeStudentAdminService students,
        FakeDefenceSessionService sessions)
    {
        InlineValidator<StudentFormDto> validator = new();
        validator.RuleFor(dto => dto.FullName).NotEmpty();
        DefaultHttpContext httpContext = new();
        return new StudentsController(students, sessions, validator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new InMemoryTempDataProvider()),
        };
    }

    private sealed class FakeStudentAdminService : IStudentAdminService
    {
        public IReadOnlyList<StudentListItemDto> Items { get; init; } = [];
        public IReadOnlyList<StudentGroupOptionDto> Groups { get; init; } = [];
        public StudentFormDto? EditForm { get; init; }
        public StudentDetailsDto? Details { get; init; }
        public DomainException? CreateError { get; init; }
        public DomainException? UpdateError { get; init; }
        public DomainException? DeleteError { get; init; }
        public StudentFormDto? LastCreate { get; private set; }
        public Guid? LastUpdatedId { get; private set; }
        public Guid? LastDeletedId { get; private set; }

        public Task<IReadOnlyList<StudentListItemDto>> GetAllAsync(Guid? defenceSessionId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items);
        public Task<StudentFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(EditForm);
        public Task<StudentDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Details);
        public Task<IReadOnlyList<StudentSessionOptionDto>> GetSessionOptionsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StudentSessionOptionDto>>([]);
        public Task<IReadOnlyList<StudentGroupOptionDto>> GetGroupOptionsAsync(Guid defenceSessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Groups);
        public Task<Guid> CreateAsync(StudentFormDto dto, CancellationToken cancellationToken = default)
        {
            LastCreate = dto;
            return CreateError is null ? Task.FromResult(Guid.NewGuid()) : Task.FromException<Guid>(CreateError);
        }
        public Task UpdateAsync(Guid id, StudentFormDto dto, CancellationToken cancellationToken = default)
        {
            LastUpdatedId = id;
            return UpdateError is null ? Task.CompletedTask : Task.FromException(UpdateError);
        }
        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            LastDeletedId = id;
            return DeleteError is null ? Task.CompletedTask : Task.FromException(DeleteError);
        }
    }

    private sealed class FakeDefenceSessionService : IDefenceSessionService
    {
        public DefenceSessionFormDto? EditForm { get; init; }
        public Task<IReadOnlyList<DefenceSessionListItemDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DefenceSessionListItemDto>>([]);
        public Task<DefenceSessionFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(EditForm);
        public Task<DefenceSessionDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DefenceSessionDetailsDto?>(null);
        public Task<Guid> CreateAsync(DefenceSessionFormDto form, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.NewGuid());
        public Task UpdateAsync(Guid id, DefenceSessionFormDto form, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ArchiveAsync(Guid id, Guid performedById, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
