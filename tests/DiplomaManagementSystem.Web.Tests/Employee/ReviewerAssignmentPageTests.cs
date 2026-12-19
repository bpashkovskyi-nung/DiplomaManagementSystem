using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class ReviewerAssignmentPageTests
{
    [Fact]
    public async Task Assignments_EmptyQueue_UsesReviewerRoleAndOptionalDocuments()
    {
        Guid actor = Guid.NewGuid();
        IAdmissionReviewService service = DispatchProxy.Create<IAdmissionReviewService, AssignmentProxy>();
        ((AssignmentProxy)(object)service).Actor = actor;
        ReviewerController controller = new(service, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test"))
                }
            }
        };

        var model = Assert.IsType<PendingCheckpointsViewModel>(Assert.IsType<ViewResult>(
            await controller.Assignments(CancellationToken.None)).Model);

        Assert.Equal(EmployeeRoleArea.Reviewer, model.RoleArea);
        Assert.False(model.RequiresDocumentFile);
        Assert.Empty(model.Items);
    }

    public class AssignmentProxy : DispatchProxy
    {
        public Guid Actor { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IAdmissionReviewService.GetReviewerAssignmentsAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            return Task.FromResult<IReadOnlyList<ReviewerAssignmentItemDto>>([]);
        }
    }
}
