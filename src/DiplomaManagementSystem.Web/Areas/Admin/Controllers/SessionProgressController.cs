using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Mapping;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Areas.Admin.Controllers;

public sealed class SessionProgressController(
    IDefenceSessionService defenceSessionService,
    ISecretaryDashboardService dashboardService,
    ISecretaryDiplomaListService diplomaListService) : AdminControllerBase(defenceSessionService)
{
    [HttpGet]
    public async Task<IActionResult> Index(
        Guid defenceSessionId,
        CancellationToken cancellationToken = default)
    {
        string? sessionLabel = await GetSessionLabelAsync(defenceSessionId, cancellationToken);
        if (sessionLabel is null)
        {
            return NotFound();
        }

        SecretaryDashboardDto? dashboard = await dashboardService.GetDashboardAsync(
            defenceSessionId,
            cancellationToken);
        if (dashboard is null)
        {
            return NotFound();
        }

        AdminSessionProgressViewModel model = new()
        {
            DefenceSessionId = defenceSessionId,
            SessionLabel = sessionLabel,
            Dashboard = SecretaryDashboardViewModelMapper.Map(dashboard),
        };

        return View(model);
    }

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
        CancellationToken cancellationToken = default)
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
}
