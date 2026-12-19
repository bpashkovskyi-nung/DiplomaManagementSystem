using System.Reflection;

using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Import.Contracts;
using DiplomaManagementSystem.Application.Import.Models;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class StudentImportBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Students_Post_RequiresKnownSessionBeforeImport(bool known)
    {
        Guid session = Guid.NewGuid();
        IDefenceSessionService sessions = DispatchProxy.Create<IDefenceSessionService, ImportProxy>();
        IStudentImportService imports = DispatchProxy.Create<IStudentImportService, ImportProxy>();
        foreach (ImportProxy proxy in new[] { (ImportProxy)(object)sessions, (ImportProxy)(object)imports })
        {
            proxy.Session = session;
            proxy.Known = known;
        }

        ImportController controller = new(imports, null!, sessions,
            Options.Create(new ImportOptions { AllowedExtensions = [".csv"], MaxFileSizeBytes = 100 }));
        using MemoryStream stream = new([1, 2]);
        ImportStudentsViewModel model = new()
        {
            DefenceSessionId = session,
            File = new FormFile(stream, 0, 2, "File", "students.csv")
        };

        IActionResult result = await controller.Students(model, CancellationToken.None);

        Assert.Equal(known, ((ImportProxy)(object)imports).Imported);
        if (known)
        {
            Assert.Same(model, Assert.IsType<ViewResult>(result).Model);
            Assert.NotNull(model.Result);
            Assert.Equal(1, model.Result.ImportedCount);
        }
        else
        {
            Assert.IsType<NotFoundResult>(result);
        }
    }

    public class ImportProxy : DispatchProxy
    {
        public Guid Session { get; set; }

        public bool Known { get; set; }

        public bool Imported { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Session, args![0]);
            if (method!.Name == nameof(IDefenceSessionService.GetForEditAsync))
            {
                return Task.FromResult(Known ? new DefenceSessionFormDto(Session, 2026, DefenceSessionType.Master, 1) : null);
            }

            Assert.Equal(nameof(IStudentImportService.ImportAsync), method.Name);
            Assert.True(Known);
            Assert.Equal("students.csv", args[2]);
            Imported = true;
            return Task.FromResult(new ImportResult { TotalRows = 1, ImportedCount = 1 });
        }
    }
}
