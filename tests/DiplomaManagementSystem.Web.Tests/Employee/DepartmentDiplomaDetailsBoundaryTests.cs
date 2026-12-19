using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class DepartmentDiplomaDetailsBoundaryTests
{
    [Fact]
    public async Task Details_WhenNotVisible_ReturnsNotFoundForCurrentEmployee()
    {
        Guid employee = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        Reader reader = new();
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

        Assert.IsType<NotFoundResult>(await controller.Details(diploma, CancellationToken.None));
        Assert.Equal((employee, diploma), reader.Request);
    }

    [Fact]
    public async Task Details_WhenIdentityInvalid_DoesNotQueryDiploma()
    {
        Reader reader = new();
        DiplomasController controller = new(null!, null!, null!, reader)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) },
            },
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => controller.Details(Guid.NewGuid(), CancellationToken.None));
        Assert.Null(reader.Request);
    }

    private sealed class Reader : IDepartmentDiplomaReadService
    {
        public (Guid, Guid)? Request { get; private set; }
        public Task<DepartmentDiplomaTimelineDto?> GetTimelineAsync(Guid employeeId, Guid diplomaId, CancellationToken cancellationToken = default)
        {
            Request = (employeeId, diplomaId);
            return Task.FromResult<DepartmentDiplomaTimelineDto?>(null);
        }
    }
}
