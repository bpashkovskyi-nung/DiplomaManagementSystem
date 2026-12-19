using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class DepartmentDiplomaDetailsDisplayTests
{
    [Fact]
    public async Task Details_VisibleDiploma_MapsStudentAndUploadPermissionsForCurrentEmployee()
    {
        Guid employee = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        Reader reader = new(new DepartmentDiplomaTimelineDto(
            diploma, Guid.NewGuid(), "Студент", "student@example.invalid", "Група", "Сесія", [],
            new StudentWorkflowProgressDto([], 0, 0, 0, null))
        {
            CanUploadSupervisorFeedback = true,
            CanUploadExternalReview = false,
        });
        DiplomasController controller = new(null!, null!, null!, reader)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, employee.ToString())], "test")),
                },
            },
        };

        ViewResult view = Assert.IsType<ViewResult>(await controller.Details(diploma, CancellationToken.None));
        DepartmentDiplomaTimelineViewModel model = Assert.IsType<DepartmentDiplomaTimelineViewModel>(view.Model);
        Assert.Equal((employee, diploma), reader.Request);
        Assert.Equal(diploma, model.Id);
        Assert.Equal("Студент", model.StudentFullName);
        Assert.Equal("Сесія", model.SessionLabel);
        Assert.True(model.CanUploadSupervisorFeedback);
        Assert.False(model.CanUploadExternalReview);
    }

    private sealed class Reader(DepartmentDiplomaTimelineDto timeline) : IDepartmentDiplomaReadService
    {
        public (Guid, Guid)? Request { get; private set; }
        public Task<DepartmentDiplomaTimelineDto?> GetTimelineAsync(Guid employeeId, Guid diplomaId, CancellationToken cancellationToken = default)
        {
            Request = (employeeId, diplomaId);
            return Task.FromResult<DepartmentDiplomaTimelineDto?>(timeline);
        }
    }
}
