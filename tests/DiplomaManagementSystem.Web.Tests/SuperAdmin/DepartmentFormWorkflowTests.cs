using System.Reflection;

using DiplomaManagementSystem.Application.SuperAdmin.DepartmentAdmins.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.DepartmentAdmins.Dtos;
using DiplomaManagementSystem.Application.SuperAdmin.Departments.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Departments.Dtos;
using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Dtos;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Controllers;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Models;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace DiplomaManagementSystem.Web.Tests.SuperAdmin;

public sealed class DepartmentFormWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Edit_Get_MapsDepartmentAndRelatedOptions(bool missingFaculty)
    {
        Guid id = Guid.NewGuid();
        Guid facultyId = Guid.NewGuid();
        IDepartmentAdminService departments = Call<IDepartmentAdminService>((method, args) =>
        {
            Assert.Equal(nameof(IDepartmentAdminService.GetForEditAsync), method.Name);
            Assert.Equal(id, args![0]);
            return Task.FromResult<DepartmentFormDto?>(new(id, facultyId, "Department", "Department gen", "D"));
        });
        IFacultyAdminService faculties = Call<IFacultyAdminService>((method, args) => method.Name switch
        {
            nameof(IFacultyAdminService.GetForEditAsync) => Task.FromResult<FacultyFormDto?>(
                missingFaculty ? null : new(facultyId, "Faculty")),
            nameof(IFacultyAdminService.GetAllAsync) => Task.FromResult<IReadOnlyList<FacultyListItemDto>>(
                [new(facultyId, "Faculty", true, 1, DateTimeOffset.UnixEpoch),
                 new(Guid.NewGuid(), "Inactive", false, 0, DateTimeOffset.UnixEpoch)]),
            _ => throw new NotSupportedException(method.Name),
        });
        IDepartmentAdminAssignmentService assignments = Call<IDepartmentAdminAssignmentService>((method, args) =>
        {
            Assert.Equal(id, args![0]);
            return method.Name switch
            {
                nameof(IDepartmentAdminAssignmentService.GetByDepartmentAsync) =>
                    Task.FromResult<IReadOnlyList<DepartmentAdminListItemDto>>([]),
                nameof(IDepartmentAdminAssignmentService.GetAssignableEmployeesAsync) =>
                    Task.FromResult<IReadOnlyList<DepartmentEmployeeOptionDto>>([]),
                _ => throw new NotSupportedException(method.Name),
            };
        });
        ISpecialtyAdminService specialties = Call<ISpecialtyAdminService>((method, args) =>
        {
            Assert.Equal(nameof(ISpecialtyAdminService.GetByDepartmentAsync), method.Name);
            Assert.Equal(id, args![0]);
            return Task.FromResult<IReadOnlyList<SpecialtyListItemDto>>([]);
        });
        DepartmentsController controller = new(departments, assignments, faculties, specialties, null!, null!);

        IActionResult result = await controller.Edit(id, CancellationToken.None);

        if (missingFaculty)
        {
            Assert.IsType<NotFoundResult>(result);
            return;
        }

        ViewResult view = Assert.IsType<ViewResult>(result);
        Assert.Equal("Form", view.ViewName);
        DepartmentFormViewModel model = Assert.IsType<DepartmentFormViewModel>(view.Model);
        Assert.Equal(id, model.Id);
        Assert.Equal(facultyId, model.FacultyId);
        Assert.Equal("Department gen", model.GenitiveName);
        Assert.Equal("Faculty", model.FacultyName);
        Assert.Equal(facultyId, Assert.Single(model.FacultyOptions).Id);
        Assert.Empty(model.Admins);
        Assert.Empty(model.EmployeeOptions);
        Assert.Empty(model.Specialties);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Form_InvalidModel_ReloadsOptionsWithoutSaving(bool edit)
    {
        Guid id = Guid.NewGuid();
        Guid facultyId = Guid.NewGuid();
        DepartmentFormViewModel model = new() { FacultyId = facultyId, Name = "" };
        IFacultyAdminService faculties = Call<IFacultyAdminService>((method, args) => method.Name switch
        {
            nameof(IFacultyAdminService.GetAllAsync) => Task.FromResult<IReadOnlyList<FacultyListItemDto>>(
                [new(facultyId, "Faculty", true, 1, DateTimeOffset.UnixEpoch)]),
            nameof(IFacultyAdminService.GetForEditAsync) => Task.FromResult<FacultyFormDto?>(new(facultyId, "Faculty")),
            _ => throw new NotSupportedException(method.Name),
        });
        IDepartmentAdminAssignmentService assignments = Call<IDepartmentAdminAssignmentService>((method, args) =>
        {
            Assert.Equal(id, args![0]);
            return method.Name switch
            {
                nameof(IDepartmentAdminAssignmentService.GetByDepartmentAsync) =>
                    Task.FromResult<IReadOnlyList<DepartmentAdminListItemDto>>([]),
                nameof(IDepartmentAdminAssignmentService.GetAssignableEmployeesAsync) =>
                    Task.FromResult<IReadOnlyList<DepartmentEmployeeOptionDto>>([]),
                _ => throw new NotSupportedException(method.Name),
            };
        });
        ISpecialtyAdminService specialties = Call<ISpecialtyAdminService>((method, args) =>
        {
            Assert.Equal(id, args![0]);
            return Task.FromResult<IReadOnlyList<SpecialtyListItemDto>>([]);
        });
        DepartmentsController controller = new(null!, assignments, faculties, specialties, null!, null!)
        {
            ObjectValidator = new AcceptModelValidator(invalid: true),
        };

        ViewResult result = Assert.IsType<ViewResult>(edit
            ? await controller.Edit(id, model, CancellationToken.None)
            : await controller.Create(model, CancellationToken.None));

        Assert.Same(model, result.Model);
        Assert.Equal("Form", result.ViewName);
        Assert.Equal("Faculty", model.FacultyName);
        Assert.Single(model.FacultyOptions);
        Assert.Contains(controller.ModelState["Name"]!.Errors, error => error.ErrorMessage == "required");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Form_ServiceOutcome_RedirectsOrReloadsOptions(bool edit, bool fails)
    {
        Guid id = Guid.NewGuid();
        Guid facultyId = Guid.NewGuid();
        DepartmentFormViewModel model = new() { FacultyId = facultyId, Name = " Department ", ShortName = "D" };
        IDepartmentAdminService departments = Call<IDepartmentAdminService>((method, args) =>
        {
            Assert.Equal(edit ? nameof(IDepartmentAdminService.UpdateAsync) : nameof(IDepartmentAdminService.CreateAsync), method.Name);
            if (edit)
            {
                Assert.Equal(id, args![0]);
            }
            DepartmentFormDto dto = Assert.IsType<DepartmentFormDto>(args![edit ? 1 : 0]);
            Assert.Equal(edit ? id : null, dto.Id);
            Assert.Equal(facultyId, dto.FacultyId);
            Assert.Equal("Department", dto.Name);
            return edit
                ? fails ? Task.FromException(new DomainException("denied")) : Task.CompletedTask
                : fails ? Task.FromException<Guid>(new DomainException("denied")) : Task.FromResult(id);
        });
        IFacultyAdminService faculties = Call<IFacultyAdminService>((method, args) => method.Name switch
        {
            nameof(IFacultyAdminService.GetAllAsync) => Task.FromResult<IReadOnlyList<FacultyListItemDto>>(
                [new(facultyId, "Faculty", true, 1, DateTimeOffset.UnixEpoch)]),
            nameof(IFacultyAdminService.GetForEditAsync) => Task.FromResult<FacultyFormDto?>(new(facultyId, "Faculty")),
            _ => throw new NotSupportedException(method.Name),
        });
        IDepartmentAdminAssignmentService assignments = Call<IDepartmentAdminAssignmentService>((method, args) =>
            method.Name switch
            {
                nameof(IDepartmentAdminAssignmentService.GetByDepartmentAsync) =>
                    Task.FromResult<IReadOnlyList<DepartmentAdminListItemDto>>([]),
                nameof(IDepartmentAdminAssignmentService.GetAssignableEmployeesAsync) =>
                    Task.FromResult<IReadOnlyList<DepartmentEmployeeOptionDto>>([]),
                _ => throw new NotSupportedException(method.Name),
            });
        ISpecialtyAdminService specialties = Call<ISpecialtyAdminService>((method, args) =>
        {
            Assert.Equal(nameof(ISpecialtyAdminService.GetByDepartmentAsync), method.Name);
            return Task.FromResult<IReadOnlyList<SpecialtyListItemDto>>([]);
        });
        DepartmentsController controller = new(departments, assignments, faculties, specialties, null!, null!)
        {
            ObjectValidator = new AcceptModelValidator(),
        };

        IActionResult result = edit
            ? await controller.Edit(id, model, CancellationToken.None)
            : await controller.Create(model, CancellationToken.None);

        if (fails)
        {
            ViewResult view = Assert.IsType<ViewResult>(result);
            Assert.Same(model, view.Model);
            Assert.Equal("Form", view.ViewName);
            Assert.Equal("Faculty", model.FacultyName);
            Assert.Single(model.FacultyOptions);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "denied");
        }
        else
        {
            RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal(nameof(DepartmentsController.Index), redirect.ActionName);
            Assert.Equal(facultyId, redirect.RouteValues!["facultyId"]);
        }
    }

    private static T Call<T>(Func<MethodInfo, object?[]?, object> handler) where T : class
    {
        T instance = DispatchProxy.Create<T, ServiceProxy>();
        ((ServiceProxy)(object)instance).Handler = handler;
        return instance;
    }

    public class ServiceProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object> Handler { get; set; } = null!;

        protected override object Invoke(MethodInfo? method, object?[]? args) => Handler(method!, args);
    }

    private sealed class AcceptModelValidator(bool invalid = false) : IObjectModelValidator
    {
        public void Validate(ActionContext actionContext, ValidationStateDictionary? validationState,
            string prefix, object? model)
        {
            if (invalid)
            {
                actionContext.ModelState.AddModelError("Name", "required");
            }
        }
    }
}
