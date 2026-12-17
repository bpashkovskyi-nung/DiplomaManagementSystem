using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Employee.Models;
using DiplomaManagementSystem.Web.Mapping;
using DiplomaManagementSystem.Web.Storage;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace DiplomaManagementSystem.Web.Areas.Employee.Controllers;

public sealed class DiplomasController(
    IDiplomaDocumentService diplomaDocumentService,
    IDepartmentProgressReportService progressReportService,
    ISecretaryDiplomaListService diplomaListService,
    IDepartmentDiplomaReadService departmentDiplomaReadService) : EmployeeControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(
        Guid? sessionId,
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
        Guid employeeId = GetUserId();
        IReadOnlyList<(Guid SessionId, string Label)> sessions =
            await progressReportService.ListDepartmentSessionsAsync(employeeId, cancellationToken);
        if (sessionId.HasValue && sessions.All(item => item.SessionId != sessionId.Value))
        {
            return NotFound();
        }

        Guid? selectedSessionId = sessionId ?? (sessions.Count > 0 ? sessions[0].SessionId : null);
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

        EmployeeSessionDiplomasPageViewModel model = new()
        {
            SelectedSessionId = selectedSessionId,
            Sessions = sessions
                .Select(item => new SelectListItem(
                    item.Label,
                    item.SessionId.ToString(),
                    item.SessionId == selectedSessionId))
                .ToList(),
        };

        if (selectedSessionId.HasValue)
        {
            DiplomaListPageDto? page = await diplomaListService.GetListAsync(
                selectedSessionId.Value,
                filter,
                cancellationToken);
            if (page is not null)
            {
                model.List = SecretaryListViewModelMapper.MapIndex(page, filter);
            }
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        DepartmentDiplomaTimelineDto? timeline = await departmentDiplomaReadService.GetTimelineAsync(
            GetUserId(),
            id,
            cancellationToken);

        if (timeline is null)
        {
            return NotFound();
        }

        DepartmentDiplomaTimelineViewModel model = new()
        {
            Id = timeline.Id,
            Documents = DiplomaDocumentMapper.Map(timeline.Documents),
            CanUploadSupervisorFeedback = timeline.CanUploadSupervisorFeedback,
            CanUploadExternalReview = timeline.CanUploadExternalReview,
            StudentFullName = timeline.StudentFullName,
            StudentEmail = timeline.StudentEmail,
            StudyGroupName = timeline.StudyGroupName,
            SessionLabel = timeline.SessionLabel,
            WorkflowProgress = WorkflowProgressMapper.Map(timeline.WorkflowProgress),
            Timeline = StudentDiplomaViewModelMapper.MapTimeline(timeline.Timeline),
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadReviewDocument(
        Guid diplomaId,
        AdmissionStep step,
        IFormFile? document,
        CancellationToken cancellationToken)
    {
        try
        {
            if (document is null)
            {
                throw new DomainException("Оберіть файл документа.");
            }

            UploadFileContent content = UploadFileMapper.ToUploadContent(document);
            using Stream contentStream = content.Content;
            await diplomaDocumentService.UploadReviewDocumentAsync(
                GetUserId(), diplomaId, step, content, cancellationToken);
            TempData["Success"] = "Документ завантажено.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = diplomaId });
    }
}
