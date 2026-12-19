using System.Reflection;

using DiplomaManagementSystem.Application.SuperAdmin.OrganizationImport;
using DiplomaManagementSystem.Application.SuperAdmin.OrganizationImport.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.OrganizationImport.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Controllers;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Models;

using FluentValidation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.SuperAdmin;

public sealed class OrganizationImportWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Index_ValidFile_MapsResultOrDomainError(bool fails)
    {
        IOrganizationStructureImportService service = DispatchProxy.Create<IOrganizationStructureImportService, ImportProxy>();
        ImportProxy proxy = (ImportProxy)(object)service;
        proxy.Fail = fails;
        using MemoryStream stream = new([123, 125]);
        FormFile file = new(stream, 0, 2, "File", "organization.json") { Headers = new HeaderDictionary() };
        OrganizationImportViewModel model = new() { File = file };
        OrganizationImportController controller = new(service, new InlineValidator<OrganizationImportViewModel>());

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index(model, CancellationToken.None));

        Assert.Same(model, result.Model);
        Assert.True(proxy.Called);
        if (fails)
        {
            Assert.Null(model.Result);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "denied");
        }
        else
        {
            Assert.Equal(2, model.Result!.FacultiesCreated);
            Assert.Equal(3, model.Result.DepartmentsUpdated);
            Assert.Equal("duplicate", Assert.Single(model.Result.Errors));
        }
    }

    public class ImportProxy : DispatchProxy
    {
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IOrganizationStructureImportService.ImportAsync), method!.Name);
            Assert.Equal(123, Assert.IsAssignableFrom<Stream>(args![0]).ReadByte());
            Assert.Equal(OrganizationStructureImportMode.CreateOnly, args[1]);
            Called = true;
            return Fail
                ? Task.FromException<OrganizationStructureImportResultDto>(new DomainException("denied"))
                : Task.FromResult(new OrganizationStructureImportResultDto(2, 0, 0, 0, 3, 0, ["duplicate"]));
        }
    }
}
