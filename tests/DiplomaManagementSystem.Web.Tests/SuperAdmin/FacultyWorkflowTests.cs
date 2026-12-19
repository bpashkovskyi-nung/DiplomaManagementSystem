using System.Reflection;

using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Faculties.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Controllers;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Models;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace DiplomaManagementSystem.Web.Tests.SuperAdmin;

public sealed class FacultyWorkflowTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Form_ServiceOutcome_MapsTrimmedNameAndReportsFailure(bool edit, bool fails)
    {
        Guid id = Guid.NewGuid();
        IFacultyAdminService service = DispatchProxy.Create<IFacultyAdminService, FacultyProxy>();
        FacultyProxy proxy = (FacultyProxy)(object)service;
        proxy.Id = id;
        proxy.Edit = edit;
        proxy.Fail = fails;
        FacultiesController controller = new(service) { ObjectValidator = new Validator() };
        FacultyFormViewModel model = new() { Name = " Faculty ", GenitiveName = "Faculty gen" };

        IActionResult result = edit
            ? await controller.Edit(id, model, CancellationToken.None)
            : await controller.Create(model, CancellationToken.None);

        Assert.True(proxy.Called);
        if (fails)
        {
            Assert.Same(model, Assert.IsType<ViewResult>(result).Model);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "denied");
        }
        else
        {
            Assert.Equal(nameof(FacultiesController.Index), Assert.IsType<RedirectToActionResult>(result).ActionName);
        }
    }

    public class FacultyProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Edit { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Edit ? nameof(IFacultyAdminService.UpdateAsync) : nameof(IFacultyAdminService.CreateAsync), method!.Name);
            if (Edit)
            {
                Assert.Equal(Id, args![0]);
            }
            Assert.Equal(new FacultyFormDto(Edit ? Id : null, "Faculty", "Faculty gen"), args![Edit ? 1 : 0]);
            Called = true;
            return Edit
                ? Fail ? Task.FromException(new DomainException("denied")) : Task.CompletedTask
                : Fail ? Task.FromException<Guid>(new DomainException("denied")) : Task.FromResult(Id);
        }
    }

    private sealed class Validator : IObjectModelValidator
    {
        public void Validate(ActionContext actionContext, ValidationStateDictionary? validationState, string prefix, object? model)
        {
        }
    }
}
