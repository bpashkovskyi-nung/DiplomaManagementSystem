using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class ImportControllerTests
{
    [Fact]
    public async Task Employees_WithoutFile_ReturnsFormWithoutImport()
    {
        ImportController controller = CreateController();
        ImportEmployeesViewModel model = new();

        ViewResult result = Assert.IsType<ViewResult>(await controller.Employees(model, CancellationToken.None));

        Assert.Same(model, result.Model);
        Assert.Null(model.Result);
        Assert.Equal("Оберіть файл.", Assert.Single(controller.ModelState[nameof(model.File)]!.Errors).ErrorMessage);
    }

    [Theory]
    [InlineData("employees.exe", 1, "Дозволені формати: .csv.")]
    [InlineData("employees.csv", 3, "Максимальний розмір файлу: 0 MB.")]
    public async Task Employees_InvalidFile_ReturnsValidationErrorWithoutImport(string name, int size, string error)
    {
        ImportController controller = CreateController();
        using MemoryStream stream = new(new byte[size]);
        ImportEmployeesViewModel model = new() { File = new FormFile(stream, 0, size, "File", name) };

        ViewResult result = Assert.IsType<ViewResult>(await controller.Employees(model, CancellationToken.None));

        Assert.Same(model, result.Model);
        Assert.Null(model.Result);
        Assert.Equal(error, Assert.Single(controller.ModelState[nameof(model.File)]!.Errors).ErrorMessage);
    }

    private static ImportController CreateController() => new(null!, null!, null!,
        Microsoft.Extensions.Options.Options.Create(new ImportOptions
        {
            AllowedExtensions = [".csv"],
            MaxFileSizeBytes = 2,
        }));
}
