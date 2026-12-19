using System.Reflection;

using DiplomaManagementSystem.Application.Admin.Employees.Contracts;
using DiplomaManagementSystem.Application.Admin.Employees.Dtos;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class EmployeeEditReadWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Edit_Get_MapsFormOrReturnsNotFound(bool exists)
    {
        Guid id = Guid.NewGuid();
        IEmployeeAdminService service = DispatchProxy.Create<IEmployeeAdminService, EditProxy>();
        EditProxy proxy = (EditProxy)(object)service;
        proxy.Id = id;
        proxy.Exists = exists;
        EmployeesController controller = new(service, null!, null!);

        IActionResult result = await controller.Edit(id, CancellationToken.None);
        if (!exists)
        {
            Assert.IsType<NotFoundResult>(result);
            return;
        }
        EmployeeFormViewModel model = Assert.IsType<EmployeeFormViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(id, model.Id);
        Assert.Equal("Test Person", model.FullName);
        Assert.Equal("test@example.invalid", model.Email);
        Assert.Equal("Test gen", model.GenitiveDisplayName);
    }

    public class EditProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Exists { get; set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IEmployeeAdminService.GetForEditAsync), method!.Name);
            Assert.Equal(Id, args![0]);
            return Task.FromResult<EmployeeFormDto?>(Exists ? new(Id, "Test Person", "test@example.invalid", null, null, null, "Test gen") : null);
        }
    }
}
