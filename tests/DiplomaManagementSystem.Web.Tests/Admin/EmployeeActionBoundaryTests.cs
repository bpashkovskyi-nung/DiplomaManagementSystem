using System.Reflection;

using DiplomaManagementSystem.Application.Admin.Employees.Contracts;
using DiplomaManagementSystem.Application.Admin.Employees.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using FluentValidation;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class EmployeeActionBoundaryTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Form_ServiceOutcome_ReturnsExpectedResult(bool edit, bool fails)
    {
        IEmployeeAdminService service = DispatchProxy.Create<IEmployeeAdminService, FormProxy>();
        FormProxy proxy = (FormProxy)(object)service;
        Guid id = Guid.NewGuid();
        proxy.Id = id;
        proxy.Edit = edit;
        proxy.Fail = fails;
        EmployeesController controller = new(service, null!, new InlineValidator<EmployeeFormDto>());
        EmployeeFormViewModel model = new() { FullName = "Test Person", Email = "test@example.invalid" };
        IActionResult action = edit ? await controller.Edit(id, model, CancellationToken.None) : await controller.Create(model, CancellationToken.None);
        Assert.True(proxy.Called);
        if (fails)
        {
            ViewResult view = Assert.IsType<ViewResult>(action);
            Assert.Equal("Form", view.ViewName);
            Assert.Same(model, view.Model);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "denied");
        }
        else
        {
            RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(action);
            Assert.Equal(edit ? "Details" : "Index", redirect.ActionName);
            if (edit)
            {
                Assert.Equal(id, redirect.RouteValues!["id"]);
            }
        }
    }

    public class FormProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Edit { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(Edit ? "UpdateAsync" : "CreateAsync", targetMethod!.Name);
            if (Edit)
            {
                Assert.Equal(Id, args![0]);
            }
            EmployeeFormDto dto = Assert.IsType<EmployeeFormDto>(args![Edit ? 1 : 0]);
            Assert.Equal("test@example.invalid", dto.Email);
            Called = true;
            if (Edit)
            {
                return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
            }
            return Fail ? Task.FromException<Guid>(new DomainException("denied")) : Task.FromResult(Id);
        }
    }

    [Fact]
    public async Task DeleteConfirmed_ExistingEmployee_RedirectsToIndex()
    {
        IEmployeeAdminService service = DispatchProxy.Create<IEmployeeAdminService, SuccessfulDeleteProxy>();
        SuccessfulDeleteProxy proxy = (SuccessfulDeleteProxy)(object)service;
        Guid id = Guid.NewGuid();
        proxy.Id = id;
        EmployeesController controller = new(service, null!, null!);
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.DeleteConfirmed(id, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(EmployeesController.Index), result.ActionName);
    }

    public class SuccessfulDeleteProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Called { get; private set; }
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(IEmployeeAdminService.DeleteAsync), targetMethod!.Name);
            Assert.Equal(Id, args![0]);
            Called = true;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Edit_UnknownEmployee_ReturnsNotFound()
    {
        IEmployeeAdminService service = DispatchProxy.Create<IEmployeeAdminService, EmployeeProxy>();
        EmployeesController controller = new(service, null!, null!);
        Assert.IsType<NotFoundResult>(await controller.Edit(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task DeleteConfirmed_DomainFailureAndMissingEmployee_ReturnsNotFound()
    {
        IEmployeeAdminService service = DispatchProxy.Create<IEmployeeAdminService, EmployeeProxy>();
        EmployeesController controller = new(service, null!, null!);
        Assert.IsType<NotFoundResult>(await controller.DeleteConfirmed(Guid.NewGuid(), CancellationToken.None));
    }

    public class EmployeeProxy : DispatchProxy
    {
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod!.Name switch
        {
            "GetForEditAsync" => Task.FromResult<DiplomaManagementSystem.Application.Admin.Employees.Dtos.EmployeeFormDto?>(null),
            "DeleteAsync" => Task.FromException(new DomainException("blocked")),
            "GetDetailsAsync" => Task.FromResult<DiplomaManagementSystem.Application.Admin.Employees.Dtos.EmployeeDetailsDto?>(null),
            _ => throw new NotSupportedException(targetMethod.Name),
        };
    }
}
