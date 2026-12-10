using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web;
using DiplomaManagementSystem.Web.Areas.Employee.Models;
using DiplomaManagementSystem.Web.Mapping;

using FluentValidation;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace DiplomaManagementSystem.Web.Areas.Employee.Controllers;

[Area("Employee")]
[Authorize(Roles = RoleNames.Employee)]
public sealed class DepartmentHeadController(
    IDepartmentHeadWorkflowService departmentHeadWorkflowService,
    IValidator<ApproveTopicDto> approveTopicValidator,
    IValidator<ReviewTopicDto> reviewTopicRejectValidator) : EmployeeControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Students(
        Guid? sessionId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<(Guid SessionId, string Label)> sessions =
            await departmentHeadWorkflowService.ListSessionsAsync(GetUserId(), cancellationToken);
        Guid? selectedSessionId = sessionId
                                  ?? (sessions.Count > 0 ? sessions[0].SessionId : null);

        IReadOnlyList<DepartmentHeadStudentOverviewDto> items =
            await departmentHeadWorkflowService.GetStudentsOverviewAsync(
                GetUserId(),
                selectedSessionId,
                cancellationToken);

        DepartmentHeadStudentsViewModel model = new()
        {
            SelectedSessionId = selectedSessionId,
            Sessions = sessions
                .Select(item => new SelectListItem(
                    item.Label,
                    item.SessionId.ToString(),
                    item.SessionId == selectedSessionId))
                .ToList(),
            Items = items.Select(item => new DepartmentHeadStudentItemViewModel
            {
                DiplomaId = item.DiplomaId,
                StudentFullName = item.StudentFullName,
                StudyGroupName = item.StudyGroupName,
                SupervisorFullName = item.SupervisorFullName,
                TopicTitle = item.TopicTitle,
                StatusDisplay = UkrainianDisplay.FormatSecretaryWorkflowStatus(
                    item.LifecycleStatus,
                    item.CurrentAdmissionStep,
                    item.AwaitingAdmissionCorrection),
            }).ToList(),
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> PendingTopics(CancellationToken cancellationToken)
    {
        IReadOnlyList<TopicReviewItemDto> items =
            await departmentHeadWorkflowService.GetPendingTopicsAsync(GetUserId(), cancellationToken);

        PendingTopicsViewModel model = new()
        {
            Items = items.Select(EmployeeViewModelMapper.MapTopicReviewItem).ToList(),
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> ApproveTopic(ApproveTopicViewModel model, CancellationToken cancellationToken) =>
        ApproveTopicAsync(
            model,
            approveTopicValidator,
            departmentHeadWorkflowService.ApproveTopicAsync,
            "Тему затверджено.",
            nameof(PendingTopics),
            cancellationToken);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> RejectTopic(ReviewTopicViewModel model, CancellationToken cancellationToken) =>
        RejectTopicAsync(
            model,
            reviewTopicRejectValidator,
            departmentHeadWorkflowService.RejectTopicAsync,
            "Тему відхилено.",
            nameof(PendingTopics),
            cancellationToken);
}
