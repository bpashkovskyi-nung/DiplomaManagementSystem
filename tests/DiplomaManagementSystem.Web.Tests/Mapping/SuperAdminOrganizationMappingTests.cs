using DiplomaManagementSystem.Application.SuperAdmin.DepartmentAdmins.Dtos;
using DiplomaManagementSystem.Application.SuperAdmin.OrganizationImport.Dtos;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Dtos;
using DiplomaManagementSystem.Web.Mapping;

namespace DiplomaManagementSystem.Web.Tests.Mapping;

public sealed class SuperAdminOrganizationMappingTests
{
    [Fact]
    public void Map_Specialty_PreservesCodeActivityAndGroupCount()
    {
        Guid id = Guid.NewGuid();
        var model = SuperAdminViewModelMapper.Map(new SpecialtyListItemDto(id, "123", "Спеціальність", false, 4, DateTimeOffset.UnixEpoch));
        Assert.Equal(id, model.Id);
        Assert.Equal("123", model.Code);
        Assert.Equal("Спеціальність", model.Name);
        Assert.False(model.IsActive);
        Assert.Equal(4, model.StudyGroupCount);
    }

    [Fact]
    public void Map_DepartmentAdminAndEmployee_PreservesDistinctIdentifiers()
    {
        Guid assignment = Guid.NewGuid();
        Guid user = Guid.NewGuid();
        var admin = SuperAdminViewModelMapper.Map(new DepartmentAdminListItemDto(assignment, user, "ПІБ", "test@example.invalid", DateTimeOffset.UnixEpoch));
        var option = SuperAdminViewModelMapper.Map(new DepartmentEmployeeOptionDto(user, "ПІБ", "test@example.invalid"));
        Assert.Equal(assignment, admin.AssignmentId);
        Assert.Equal(user, admin.UserId);
        Assert.Equal(user, option.Id);
        Assert.Equal(admin.Email, option.Email);
    }

    [Fact]
    public void Map_ImportResult_PreservesPartialFailureDiagnostics()
    {
        string[] errors = ["Некоректна кафедра"];
        var model = SuperAdminViewModelMapper.Map(new OrganizationStructureImportResultDto(1, 2, 3, 4, 5, 6, errors));
        Assert.Equal(1, model.FacultiesCreated);
        Assert.Equal(2, model.FacultiesUpdated);
        Assert.Equal(3, model.FacultiesSkipped);
        Assert.Equal(4, model.DepartmentsCreated);
        Assert.Equal(5, model.DepartmentsUpdated);
        Assert.Equal(6, model.DepartmentsSkipped);
        Assert.Equal(errors, model.Errors);
    }
}
