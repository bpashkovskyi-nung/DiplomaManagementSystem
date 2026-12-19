using System.Reflection;

using DiplomaManagementSystem.Application.SuperAdmin.Departments.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Departments.Dtos;
using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Dtos;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Controllers;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Models;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.SuperAdmin;

public sealed class DepartmentIndexWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Index_FacultyAvailability_MapsOnlyExistingFacultyDepartments(bool exists)
    {
        Guid facultyId = Guid.NewGuid();
        Guid departmentId = Guid.NewGuid();
        IFacultyAdminService faculties = DispatchProxy.Create<IFacultyAdminService, IndexProxy>();
        IndexProxy faculty = (IndexProxy)(object)faculties;
        faculty.Faculty = facultyId;
        faculty.Exists = exists;
        IDepartmentAdminService departments = DispatchProxy.Create<IDepartmentAdminService, IndexProxy>();
        IndexProxy department = (IndexProxy)(object)departments;
        department.Faculty = facultyId;
        department.Department = departmentId;
        DepartmentsController controller = new(departments, null!, faculties, null!, null!, null!);

        IActionResult result = await controller.Index(facultyId, CancellationToken.None);
        Assert.Equal(exists, department.Called);
        if (!exists)
        {
            Assert.IsType<NotFoundResult>(result);
            return;
        }
        DepartmentListViewModel model = Assert.IsType<DepartmentListViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(facultyId, model.FacultyId);
        Assert.Equal("Faculty", model.FacultyName);
        Assert.Equal(departmentId, Assert.Single(model.Items).Id);
    }

    public class IndexProxy : DispatchProxy
    {
        public Guid Faculty { get; set; }
        public Guid Department { get; set; }
        public bool Exists { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Faculty, args![0]);
            Called = true;
            return method!.Name switch
            {
                nameof(IFacultyAdminService.GetForEditAsync) => Task.FromResult<FacultyFormDto?>(Exists ? new(Faculty, "Faculty") : null),
                nameof(IDepartmentAdminService.GetAllAsync) => Task.FromResult<IReadOnlyList<DepartmentListItemDto>>(
                    [new(Department, Faculty, "Faculty", "Department", 2, true, DateTimeOffset.UnixEpoch)]),
                _ => throw new NotSupportedException(method.Name),
            };
        }
    }
}
