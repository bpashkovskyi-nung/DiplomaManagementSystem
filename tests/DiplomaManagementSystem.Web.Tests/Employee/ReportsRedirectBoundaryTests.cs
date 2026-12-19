using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class ReportsRedirectBoundaryTests
{
    [Fact]
    public void Diplomas_PreservesSelectedFiltersInRedirect()
    {
        Guid session = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        ReportsController controller = new(null!);
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(controller.Diplomas(
            session, DiplomaLifecycleStatus.DocumentsInProgress, AdmissionStep.ExternalReview, null,
            true, TopicVersionStatus.Approved, ReviewAssignmentStatus.Assigned, true, group, "Student"));

        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Diplomas", result.ControllerName);
        Assert.Equal(session, result.RouteValues!["sessionId"]);
        Assert.Equal(group, result.RouteValues["studyGroupId"]);
        Assert.Equal(AdmissionStep.ExternalReview, result.RouteValues["currentAdmissionStep"]);
        Assert.Equal("Student", result.RouteValues["search"]);
    }
}
