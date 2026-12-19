using System.Reflection;

using DiplomaManagementSystem.Application.Admin.Employees.Contracts;
using DiplomaManagementSystem.Application.Admin.Employees.Dtos;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class EmployeeIndexWorkflowTests
{
    [Fact]
    public async Task Index_Employees_MapsMissingAcademicFields()
    {
        IEmployeeAdminService service = DispatchProxy.Create<IEmployeeAdminService, EmployeeProxy>();
        EmployeesController controller = new(service, null!, null!);

        ViewResult view = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None));
        EmployeeListViewModel model = Assert.IsType<EmployeeListViewModel>(view.Model);
        EmployeeListItemViewModel item = Assert.Single(model.Items);
        Assert.Equal("Test Person", item.FullName);
        Assert.Equal("test@example.invalid", item.Email);
        Assert.Equal("—", item.AcademicRankDisplay);
        Assert.Equal("—", item.ScientificDegree);
        Assert.Equal("—", item.GenitiveDisplayName);
    }

    public class EmployeeProxy : DispatchProxy
    {
        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IEmployeeAdminService.GetAllAsync), method!.Name);
            return Task.FromResult<IReadOnlyList<EmployeeListItemDto>>(
                [new(Guid.NewGuid(), "Test Person", "test@example.invalid", null, null, null, DateTimeOffset.UnixEpoch)]);
        }
    }
}
