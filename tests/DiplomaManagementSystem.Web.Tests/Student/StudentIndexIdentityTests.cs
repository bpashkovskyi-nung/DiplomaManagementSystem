using System.Security.Claims;

using DiplomaManagementSystem.Web.Areas.Student.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Student;

public sealed class StudentIndexIdentityTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task Index_InvalidIdentity_RejectsBeforeLoadingDiploma(string? id)
    {
        ClaimsIdentity identity = new(id is null ? [] : [new Claim(ClaimTypes.NameIdentifier, id)], "test");
        DiplomaController controller = new(null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) },
            },
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => controller.Index(CancellationToken.None));
    }
}
