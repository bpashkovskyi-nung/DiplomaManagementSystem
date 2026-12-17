using System.Security.Claims;

using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Areas.Employee.Models;
using DiplomaManagementSystem.Web.Mapping;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Areas.Admin.Controllers;

public sealed class SessionProgressController(
    IDefenceSessionService defenceSessionService,
    ISecretaryDiplomaListService diplomaListService,
    IDepartmentDiplomaReadService departmentDiplomaReadService) : AdminControllerBase(defenceSessionService)
{
    [HttpGet]
    public IActionResult Index(Guid defenceSessionId) =>
        RedirectToAction(nameof(Diplomas), new { defenceSessionId });

    [HttpGet]
    public async Task<IActionResult> Diplomas(
        Guid defenceSessionId,
        DiplomaLifecycleStatus? lifecycleStatus,
        AdmissionStep? currentAdmissionStep,
        SupervisorAssignmentStatus? supervisorAssignmentStatus,
        bool? hasSupervisorId,
        TopicVersionStatus? topicVersionStatus,
        ReviewAssignmentStatus? reviewAssignmentStatus,
        bool? hasReviewerAssigned,
        bool? awaitingAdmissionCorrection,
        Guid? studyGroupId,
        string? search,
        CancellationToken cancellationToken,
        Guid? supervisorId = null,
        Guid? reviewerId = null,
        string? sort = null,
        bool descending = false)
    {
        string? sessionLabel = await GetSessionLabelAsync(defenceSessionId, cancellationToken);
        if (sessionLabel is null)
        {
            return NotFound();
        }

        DiplomaListFilterDto filter = new(
            lifecycleStatus,
            currentAdmissionStep,
            supervisorAssignmentStatus,
            null,
            studyGroupId,
            search,
            hasSupervisorId,
            topicVersionStatus,
            reviewAssignmentStatus,
            hasReviewerAssigned,
            awaitingAdmissionCorrection);
        filter = filter with { SupervisorId = supervisorId, ReviewerId = reviewerId, Sort = sort, Descending = descending };

        DiplomaListPageDto? page = await diplomaListService.GetListAsync(
            defenceSessionId,
            filter,
            cancellationToken);
        if (page is null)
        {
            return NotFound();
        }

        AdminSessionDiplomasViewModel model = new()
        {
            DefenceSessionId = defenceSessionId,
            SessionLabel = sessionLabel,
            List = SecretaryListViewModelMapper.MapIndex(page, filter),
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken = default)
    {
        string? userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdValue is null || !Guid.TryParse(userIdValue, out Guid userId))
        {
            return Challenge();
        }

        DepartmentDiplomaTimelineDto? timeline = await departmentDiplomaReadService.GetTimelineAsync(
            userId,
            id,
            cancellationToken);
        if (timeline is null)
        {
            return NotFound();
        }

        string? sessionLabel = await GetSessionLabelAsync(timeline.DefenceSessionId, cancellationToken);
        if (sessionLabel is null)
        {
            return NotFound();
        }

        DepartmentDiplomaTimelineViewModel model = new()
        {
            Id = timeline.Id,
            StudentFullName = timeline.StudentFullName,
            StudentEmail = timeline.StudentEmail,
            StudyGroupName = timeline.StudyGroupName,
            SessionLabel = sessionLabel,
            WorkflowProgress = WorkflowProgressMapper.Map(timeline.WorkflowProgress),
            Timeline = StudentDiplomaViewModelMapper.MapTimeline(timeline.Timeline),
        };

        ViewData["DefenceSessionId"] = timeline.DefenceSessionId;
        return View(model);
    }
}
