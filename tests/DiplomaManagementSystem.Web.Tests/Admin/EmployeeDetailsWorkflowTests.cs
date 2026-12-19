using System.Reflection;

using DiplomaManagementSystem.Application.Admin.Employees.Contracts;
using DiplomaManagementSystem.Application.Admin.Employees.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class EmployeeDetailsWorkflowTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task DetailsOrDelete_MapsEmployeeOrReturnsNotFound(bool delete, bool missing)
    {
        Guid id = Guid.NewGuid();
        IEmployeeAdminService service = DispatchProxy.Create<IEmployeeAdminService, DetailsProxy>();
        DetailsProxy proxy = (DetailsProxy)(object)service;
        proxy.Id = id;
        proxy.Missing = missing;
        EmployeesController controller = new(service, null!, null!);

        IActionResult result = delete
            ? await controller.Delete(id, CancellationToken.None)
            : await controller.Details(id, CancellationToken.None);

        Assert.True(proxy.Called);
        if (missing)
        {
            Assert.IsType<NotFoundResult>(result);
        }
        else if (delete)
        {
            EmployeeDeleteViewModel model = Assert.IsType<EmployeeDeleteViewModel>(Assert.IsType<ViewResult>(result).Model);
            Assert.Equal(id, model.Id);
            Assert.True(model.HasAssignments);
            Assert.Equal("test@example.invalid", model.Email);
        }
        else
        {
            EmployeeDetailsViewModel model = Assert.IsType<EmployeeDetailsViewModel>(Assert.IsType<ViewResult>(result).Model);
            Assert.Equal(id, model.Id);
            Assert.Equal("—", model.AcademicRankDisplay);
            Assert.Equal("—", model.ScientificDegree);
            Assert.Equal("—", model.GenitiveDisplayName);
            Assert.True(model.HasAssignments);
        }
    }

    [Fact]
    public async Task DeleteConfirmed_ExistingAssignedEmployee_ShowsErrorAndPreservesDetails()
    {
        Guid id = Guid.NewGuid();
        IEmployeeAdminService service = DispatchProxy.Create<IEmployeeAdminService, DetailsProxy>();
        DetailsProxy proxy = (DetailsProxy)(object)service;
        proxy.Id = id;
        EmployeesController controller = new(service, null!, null!);

        ViewResult result = Assert.IsType<ViewResult>(await controller.DeleteConfirmed(id, CancellationToken.None));

        Assert.Equal(id, Assert.IsType<EmployeeDeleteViewModel>(result.Model).Id);
        Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "assigned");
        Assert.True(proxy.Called);
    }

    public class DetailsProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Missing { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Id, args![0]);
            Called = true;
            return method!.Name switch
            {
                nameof(IEmployeeAdminService.GetDetailsAsync) => Task.FromResult<EmployeeDetailsDto?>(
                    Missing ? null : new(Id, "Test Person", "test@example.invalid", null, null, null, true, DateTimeOffset.UnixEpoch)),
                nameof(IEmployeeAdminService.DeleteAsync) => Task.FromException(new DomainException("assigned")),
                _ => throw new NotSupportedException(method.Name),
            };
        }
    }
}
