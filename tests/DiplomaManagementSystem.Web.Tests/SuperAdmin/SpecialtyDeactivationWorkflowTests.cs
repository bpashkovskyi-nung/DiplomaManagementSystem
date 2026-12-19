using System.Reflection;

using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Contracts;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Controllers;
using DiplomaManagementSystem.Web.Tests.Support;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.SuperAdmin;

public sealed class SpecialtyDeactivationWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeactivateSpecialty_ServiceOutcome_RedirectsToParentDepartment(bool fails)
    {
        Guid specialty = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        ISpecialtyAdminService service = DispatchProxy.Create<ISpecialtyAdminService, SpecialtyProxy>();
        SpecialtyProxy proxy = (SpecialtyProxy)(object)service;
        proxy.Id = specialty;
        proxy.Fail = fails;
        DefaultHttpContext http = new();
        DepartmentsController controller = new(null!, null!, null!, service, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.DeactivateSpecialty(specialty, department, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(DepartmentsController.Edit), result.ActionName);
        Assert.Equal(department, result.RouteValues!["id"]);
        Assert.Equal(fails ? "denied" : "Спеціальність деактивовано.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class SpecialtyProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(ISpecialtyAdminService.DeactivateAsync), method!.Name);
            Assert.Equal(Id, args![0]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }
}
