using System.Reflection;

using DiplomaManagementSystem.Application.Admin.Employees.Contracts;
using DiplomaManagementSystem.Application.Admin.Employees.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using FluentValidation;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class EmployeeEditBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Edit_Post_UsesRouteIdAndReportsDomainFailure(bool fails)
    {
        Guid id = Guid.NewGuid();
        IEmployeeAdminService service = DispatchProxy.Create<IEmployeeAdminService, EmployeeProxy>();
        EmployeeProxy proxy = (EmployeeProxy)(object)service;
        proxy.Id = id;
        proxy.Fail = fails;
        EmployeesController controller = new(service, null!, new InlineValidator<EmployeeFormDto>());
        EmployeeFormViewModel model = new() { Id = Guid.NewGuid(), FullName = "Employee", Email = "employee@example.invalid" };

        IActionResult result = await controller.Edit(id, model, CancellationToken.None);

        Assert.True(proxy.Called);
        Assert.Equal(id, model.Id);
        if (fails)
        {
            Assert.Same(model, Assert.IsType<ViewResult>(result).Model);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "denied");
        }
        else
        {
            Assert.Equal("Details", Assert.IsType<RedirectToActionResult>(result).ActionName);
        }
    }

    [Fact]
    public async Task EditGet_MissingEmployee_ReturnsNotFound()
    {
        IEmployeeAdminService service = DispatchProxy.Create<IEmployeeAdminService, EmployeeProxy>();
        ((EmployeeProxy)(object)service).Id = Guid.Empty;
        EmployeesController controller = new(service, null!, null!);

        Assert.IsType<NotFoundResult>(await controller.Edit(Guid.Empty, CancellationToken.None));
    }

    public class EmployeeProxy : DispatchProxy
    {
        public Guid Id { get; set; }

        public bool Fail { get; set; }

        public bool Called { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Id, args![0]);
            if (method!.Name == nameof(IEmployeeAdminService.GetForEditAsync))
            {
                return Task.FromResult<EmployeeFormDto?>(null);
            }

            Assert.Equal(nameof(IEmployeeAdminService.UpdateAsync), method.Name);
            Assert.Equal(Id, Assert.IsType<EmployeeFormDto>(args[1]).Id);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }
}
