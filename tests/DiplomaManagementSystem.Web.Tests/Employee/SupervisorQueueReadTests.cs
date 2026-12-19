using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class SupervisorQueueReadTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Queue_EmptyResults_RenderRoleSpecificModel(int queue)
    {
        Guid actor = Guid.NewGuid();
        ISupervisorWorkflowService workflow = DispatchProxy.Create<ISupervisorWorkflowService, QueueProxy>();
        IAdmissionReviewService review = DispatchProxy.Create<IAdmissionReviewService, QueueProxy>();
        ((QueueProxy)(object)workflow).Actor = actor;
        ((QueueProxy)(object)review).Actor = actor;
        SupervisorController controller = new(workflow, null!, null!, null!, null!, null!, review,
            null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
                },
            },
        };

        ViewResult result = Assert.IsType<ViewResult>(queue switch
        {
            0 => await controller.PendingStudents(CancellationToken.None),
            1 => await controller.TopicReviews(CancellationToken.None),
            _ => await controller.Checkpoints(CancellationToken.None),
        });
        if (queue == 0)
        {
            Assert.Empty(Assert.IsType<PendingStudentsViewModel>(result.Model).Items);
        }
        else if (queue == 1)
        {
            Assert.Empty(Assert.IsType<TopicReviewsViewModel>(result.Model).Items);
        }
        else
        {
            PendingCheckpointsViewModel model = Assert.IsType<PendingCheckpointsViewModel>(result.Model);
            Assert.Empty(model.Items);
            Assert.False(model.RequiresDocumentFile);
            Assert.Equal(EmployeeRoleArea.Supervisor, model.RoleArea);
        }
    }

    public class QueueProxy : DispatchProxy
    {
        public Guid Actor { get; set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Actor, args![0]);
            return method!.Name switch
            {
                nameof(ISupervisorWorkflowService.GetPendingStudentsAsync) => Task.FromResult<IReadOnlyList<PendingStudentDto>>([]),
                nameof(ISupervisorWorkflowService.GetTopicReviewsAsync) => Task.FromResult<IReadOnlyList<TopicReviewItemDto>>([]),
                nameof(IAdmissionReviewService.GetSupervisorFeedbackPendingAsync) => Task.FromResult<IReadOnlyList<PendingCheckpointItemDto>>([]),
                _ => throw new NotSupportedException(method.Name),
            };
        }
    }
}
