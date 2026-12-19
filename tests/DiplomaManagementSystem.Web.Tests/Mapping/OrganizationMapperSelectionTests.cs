using DiplomaManagementSystem.Application.SuperAdmin.Departments.Dtos;
using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Dtos;
using DiplomaManagementSystem.Web.Mapping;

namespace DiplomaManagementSystem.Web.Tests.Mapping;

public sealed class OrganizationMapperSelectionTests
{
    [Fact]
    public void Map_DepartmentAndFaculty_PreservesHierarchyAndActiveState()
    {
        Guid facultyId = Guid.NewGuid();
        Guid departmentId = Guid.NewGuid();
        FacultyListItemDto faculty = new(facultyId, "Faculty", false, 3, DateTimeOffset.UnixEpoch);
        DepartmentListItemDto department = new(departmentId, facultyId, "Faculty", "Department", 2, true, DateTimeOffset.UnixEpoch);
        var facultyView = SuperAdminViewModelMapper.Map(faculty);
        var option = SuperAdminViewModelMapper.MapOption(faculty);
        var departmentView = SuperAdminViewModelMapper.Map(department);

        Assert.Equal(facultyId, facultyView.Id);
        Assert.False(facultyView.IsActive);
        Assert.Equal(3, facultyView.DepartmentCount);
        Assert.Equal(facultyId, option.Id);
        Assert.Equal(departmentId, departmentView.Id);
        Assert.Equal(facultyId, departmentView.FacultyId);
        Assert.Equal("Faculty", departmentView.FacultyName);
        Assert.True(departmentView.IsActive);
        Assert.Equal(2, departmentView.SpecialtyCount);
    }
}
