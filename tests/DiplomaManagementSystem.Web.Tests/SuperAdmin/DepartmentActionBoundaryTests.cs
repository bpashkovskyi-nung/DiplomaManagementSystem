using System.Reflection;

using DiplomaManagementSystem.Application.SuperAdmin.DepartmentAdmins.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.DepartmentAdmins.Dtos;
using DiplomaManagementSystem.Application.SuperAdmin.Departments.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Contracts;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Controllers;
using DiplomaManagementSystem.Web.Tests.Support;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.SuperAdmin;

public sealed class DepartmentActionBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EditOrEnter_UnknownDepartment_ReturnsNotFound(bool enter)
    {
        Guid id = Guid.NewGuid();
        IDepartmentAdminService service = DispatchProxy.Create<IDepartmentAdminService, MissingProxy>();
        MissingProxy proxy = (MissingProxy)(object)service;
        proxy.Id = id;
        DepartmentsController controller = new(service, null!, null!, null!, null!, null!);
        IActionResult result = enter ? await controller.Enter(id, CancellationToken.None) : await controller.Edit(id, CancellationToken.None);
        Assert.IsType<NotFoundResult>(result);
        Assert.True(proxy.Called);
    }

    public class MissingProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Called { get; private set; }
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(IDepartmentAdminService.GetForEditAsync), targetMethod!.Name);
            Assert.Equal(Id, args![0]);
            Called = true;
            return Task.FromResult<DiplomaManagementSystem.Application.SuperAdmin.Departments.Dtos.DepartmentFormDto?>(null);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemoveAdmin_ServiceOutcome_RedirectsToDepartment(bool fails)
    {
        Guid assignment = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        IDepartmentAdminAssignmentService service = DispatchProxy.Create<IDepartmentAdminAssignmentService, RemovalProxy>();
        RemovalProxy proxy = (RemovalProxy)(object)service;
        proxy.Assignment = assignment;
        proxy.Fail = fails;
        DefaultHttpContext context = new();
        DepartmentsController controller = new(null!, service, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.RemoveAdmin(assignment, department, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal("Edit", result.ActionName);
        Assert.Equal(department, result.RouteValues!["id"]);
        Assert.Equal(fails ? "denied" : "Призначення знято.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class RemovalProxy : DispatchProxy
    {
        public Guid Assignment { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(IDepartmentAdminAssignmentService.RemoveAsync), targetMethod!.Name);
            Assert.Equal(Assignment, args![0]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deactivate_ServiceOutcome_PreservesFacultyRedirect(bool fails)
    {
        Guid department = Guid.NewGuid();
        Guid faculty = Guid.NewGuid();
        IDepartmentAdminService service = DispatchProxy.Create<IDepartmentAdminService, DeactivateProxy>();
        DeactivateProxy proxy = (DeactivateProxy)(object)service;
        proxy.Department = department;
        proxy.Fail = fails;
        DefaultHttpContext context = new();
        DepartmentsController controller = new(service, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.Deactivate(department, faculty, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal("Index", result.ActionName);
        Assert.Equal(faculty, result.RouteValues!["facultyId"]);
        if (fails)
        {
            Assert.Equal("denied", controller.TempData["Error"]);
        }
    }

    public class DeactivateProxy : DispatchProxy
    {
        public Guid Department { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(IDepartmentAdminService.DeactivateAsync), targetMethod!.Name);
            Assert.Equal(Department, args![0]);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AssignAdmin_ServiceOutcome_PreservesDepartmentRedirect(bool fails)
    {
        Guid department = Guid.NewGuid();
        Guid user = Guid.NewGuid();
        IDepartmentAdminAssignmentService service = DispatchProxy.Create<IDepartmentAdminAssignmentService, AssignmentProxy>();
        AssignmentProxy proxy = (AssignmentProxy)(object)service;
        proxy.Department = department;
        proxy.User = user;
        proxy.Fail = fails;
        DefaultHttpContext context = new();
        DepartmentsController controller = new(null!, service, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.AssignAdmin(department, Guid.NewGuid(), user, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal("Edit", result.ActionName);
        Assert.Equal(department, result.RouteValues!["id"]);
        Assert.Equal(fails ? "denied" : "Адміністратора призначено.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class AssignmentProxy : DispatchProxy
    {
        public Guid Department { get; set; }
        public Guid User { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(IDepartmentAdminAssignmentService.AssignAsync), targetMethod!.Name);
            DepartmentAdminAssignDto dto = Assert.IsType<DepartmentAdminAssignDto>(args![0]);
            Assert.Equal(Department, dto.DepartmentId);
            Assert.Equal(User, dto.UserId);
            Called = true;
            return Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Index_WithoutFaculty_RedirectsToFacultySelection()
    {
        DepartmentsController controller = new(null!, null!, null!, null!, null!, null!);
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Index(null, CancellationToken.None));
        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Faculties", result.ControllerName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddSpecialty_ServiceOutcome_RedirectsToDepartment(bool fails)
    {
        Guid department = Guid.NewGuid();
        ISpecialtyAdminService service = DispatchProxy.Create<ISpecialtyAdminService, SpecialtyProxy>();
        SpecialtyProxy proxy = (SpecialtyProxy)(object)service;
        proxy.Fail = fails;
        DefaultHttpContext context = new();
        DepartmentsController controller = new(null!, null!, null!, service, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.AddSpecialty(department, Guid.NewGuid(), "123", "Name", null, CancellationToken.None));
        Assert.True(proxy.Called);
        Assert.Equal("Edit", result.ActionName);
        Assert.Equal(department, result.RouteValues!["id"]);
        Assert.Equal(fails ? "denied" : "Спеціальність додано.", controller.TempData[fails ? "Error" : "Success"]);
    }

    public class SpecialtyProxy : DispatchProxy
    {
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal("CreateAsync", targetMethod!.Name);
            Called = true;
            return Fail ? Task.FromException<Guid>(new DomainException("denied")) : Task.FromResult(Guid.NewGuid());
        }
    }
}
