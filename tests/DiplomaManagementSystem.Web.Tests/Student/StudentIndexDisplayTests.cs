using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Application.Student.Contracts;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Web.Areas.Student.Controllers;
using DiplomaManagementSystem.Web.Areas.Student.Models;
using DiplomaManagementSystem.Web.Tests.Mapping;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Student;

public sealed class StudentIndexDisplayTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Index_DiplomaAndEmptyState_LoadsOnlyCurrentStudent(bool hasDiploma)
    {
        Guid student = Guid.NewGuid();
        Services services = new(hasDiploma);
        DiplomaController controller = new(services, services, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, student.ToString())], "test")),
                },
            },
        };

        ViewResult view = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None));
        MyDiplomaViewModel model = Assert.IsType<MyDiplomaViewModel>(view.Model);
        Assert.Equal(student, services.DiplomaStudent);
        Assert.Equal(student, services.DateStudent);
        Assert.Equal(hasDiploma, model.HasDiploma);
    }

    private sealed class Services(bool hasDiploma) : IStudentDiplomaService, IDefenceDateRequestService
    {
        public Guid? DiplomaStudent { get; private set; }
        public Guid? DateStudent { get; private set; }
        public Task<MyDiplomaDto> GetMyDiplomaAsync(Guid studentId, CancellationToken cancellationToken = default)
        {
            DiplomaStudent = studentId;
            return Task.FromResult(hasDiploma ? MapperTestFixtures.CreateMyDiplomaDto() : MapperTestFixtures.CreateEmptyMyDiplomaDto());
        }
        public Task<DefenceDateRequestFormDto?> GetFormForStudentAsync(Guid studentId, CancellationToken cancellationToken = default)
        {
            DateStudent = studentId;
            return Task.FromResult<DefenceDateRequestFormDto?>(null);
        }
        public Task<DefenceDateRequestFormDto?> GetFormForSupervisorAsync(Guid supervisorId, Guid diplomaId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task RequestAsStudentAsync(Guid studentId, RequestDefenceDateDto request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task RequestAsSupervisorAsync(Guid supervisorId, RequestDefenceDateDto request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SelectSupervisorAsync(Guid studentId, SelectSupervisorDto request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SubmitTopicAsync(Guid studentId, SubmitTopicDto request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeclareWorkReadyAsync(Guid studentId, Guid diplomaId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task UploadWorkAsync(Guid studentId, Guid diplomaId, UploadFileContent file, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
