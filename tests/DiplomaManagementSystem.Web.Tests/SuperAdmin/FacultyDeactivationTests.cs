using System.Reflection;

using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Contracts;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Controllers;
using DiplomaManagementSystem.Web.Tests.Support;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.SuperAdmin;

public sealed class FacultyDeactivationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deactivate_ServiceOutcome_RedirectsAndPreservesError(bool fails)
    {
        Guid id = Guid.NewGuid();
        IFacultyAdminService service = DispatchProxy.Create<IFacultyAdminService, FacultyProxy>();
        FacultyProxy proxy = (FacultyProxy)(object)service;
        proxy.Id = id;
        proxy.Fail = fails;
        DefaultHttpContext http = new();
        FacultiesController controller = new(service)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(await controller.Deactivate(id, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal(nameof(FacultiesController.Index), redirect.ActionName);
        if (fails)
        {
            Assert.Equal("denied", controller.TempData["Error"]);
        }
        else
        {
            Assert.Empty(controller.TempData);
        }
    }

    public class FacultyProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IFacultyAdminService.DeactivateAsync), method!.Name);
            Assert.Equal(Id, args![0]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }
}
