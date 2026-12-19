using System.Reflection;

using DiplomaManagementSystem.Application.Import.Contracts;
using DiplomaManagementSystem.Application.Import.Models;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class ImportFileValidationWorkflowTests
{
    [Fact]
    public async Task Employees_ValidFile_MapsImportResult()
    {
        IEmployeeImportService service = DispatchProxy.Create<IEmployeeImportService, ImportProxy>();
        ImportProxy proxy = (ImportProxy)(object)service;
        using MemoryStream stream = new([1, 2, 3]);
        FormFile file = new(stream, 0, 3, "File", "staff.csv") { Headers = new HeaderDictionary() };
        ImportController controller = new(null!, service, null!, Options.Create(new ImportOptions()));
        ImportEmployeesViewModel model = new() { File = file };

        ViewResult view = Assert.IsType<ViewResult>(await controller.Employees(model, CancellationToken.None));

        Assert.Same(model, view.Model);
        Assert.True(proxy.Called);
        Assert.Equal(3, model.Result!.TotalRows);
        Assert.Equal(2, model.Result.ImportedCount);
        Assert.Equal(1, model.Result.SkippedCount);
        Assert.Equal("invalid row", Assert.Single(model.Result.Errors));
    }

    public class ImportProxy : DispatchProxy
    {
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IEmployeeImportService.ImportAsync), method!.Name);
            Assert.Equal(1, Assert.IsAssignableFrom<Stream>(args![0]).ReadByte());
            Assert.Equal("staff.csv", args[1]);
            Called = true;
            return Task.FromResult(new ImportResult { TotalRows = 3, ImportedCount = 2, SkippedCount = 1, Errors = ["invalid row"] });
        }
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("empty.csv", 0)]
    [InlineData("unsafe.exe", 1)]
    [InlineData("large.csv", 4)]
    public async Task Employees_InvalidFile_ReturnsFormWithoutImport(string? name, int size)
    {
        using MemoryStream stream = new(new byte[size]);
        IFormFile? file = name is null ? null : new FormFile(stream, 0, size, "File", name)
        {
            Headers = new HeaderDictionary(),
        };
        ImportController controller = new(null!, null!, null!, Options.Create(new ImportOptions
        {
            AllowedExtensions = [".csv"],
            MaxFileSizeBytes = 3,
        }));
        ImportEmployeesViewModel model = new() { File = file };

        ViewResult result = Assert.IsType<ViewResult>(await controller.Employees(model, CancellationToken.None));

        Assert.Same(model, result.Model);
        Assert.NotEmpty(controller.ModelState["File"]!.Errors);
    }
}
