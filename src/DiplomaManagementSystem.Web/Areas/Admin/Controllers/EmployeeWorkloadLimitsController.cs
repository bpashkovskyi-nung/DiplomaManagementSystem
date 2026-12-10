using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Contracts;
using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Extensions;

using FluentValidation;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Areas.Admin.Controllers;

public sealed class EmployeeWorkloadLimitsController(
    IEmployeeWorkloadLimitAdminService workloadLimitAdminService,
    IDefenceSessionService defenceSessionService,
    IValidator<SetEmployeeWorkloadLimitsBatchDto> batchValidator) : AdminControllerBase(defenceSessionService)
{
    [HttpGet]
    public async Task<IActionResult> Index(Guid defenceSessionId, CancellationToken cancellationToken)
    {
        EmployeeWorkloadLimitsViewModel? model = await BuildViewModelAsync(defenceSessionId, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAll(EmployeeWorkloadLimitsViewModel model, CancellationToken cancellationToken)
    {
        SetEmployeeWorkloadLimitsBatchDto dto = new(
            model.DefenceSessionId,
            model.Rows
                .SelectMany(row => row.Cells.Select(cell => new SetEmployeeWorkloadLimitItemDto(
                    cell.StudyGroupId,
                    row.EmployeeId,
                    cell.MaxSupervisorStudents,
                    cell.MaxReviewerStudents)))
                .ToList());

        if (!await this.TryValidateFormAsync(batchValidator, dto, cancellationToken))
        {
            EmployeeWorkloadLimitsViewModel? viewModel = await BuildViewModelAsync(model.DefenceSessionId, cancellationToken);
            if (viewModel is null)
            {
                return NotFound();
            }

            ApplyPostedValues(viewModel, model);
            return View("Index", viewModel);
        }

        try
        {
            await workloadLimitAdminService.SetLimitsBatchAsync(dto, cancellationToken);
            TempData["Success"] = "Ліміти збережено.";
            return RedirectToAction(nameof(Index), new { defenceSessionId = model.DefenceSessionId });
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            EmployeeWorkloadLimitsViewModel? result = await BuildViewModelAsync(model.DefenceSessionId, cancellationToken);
            if (result is null)
            {
                return NotFound();
            }

            ApplyPostedValues(result, model);
            return View("Index", result);
        }
    }

    private static void ApplyPostedValues(
        EmployeeWorkloadLimitsViewModel target,
        EmployeeWorkloadLimitsViewModel posted)
    {
        Dictionary<Guid, EmployeeWorkloadLimitRowViewModel> postedByEmployee =
            posted.Rows.ToDictionary(row => row.EmployeeId);

        foreach (EmployeeWorkloadLimitRowViewModel row in target.Rows)
        {
            if (!postedByEmployee.TryGetValue(row.EmployeeId, out EmployeeWorkloadLimitRowViewModel? postedRow))
            {
                continue;
            }

            Dictionary<Guid, EmployeeWorkloadLimitCellViewModel> postedCells =
                postedRow.Cells.ToDictionary(cell => cell.StudyGroupId);

            foreach (EmployeeWorkloadLimitCellViewModel cell in row.Cells)
            {
                if (!postedCells.TryGetValue(cell.StudyGroupId, out EmployeeWorkloadLimitCellViewModel? postedCell))
                {
                    continue;
                }

                cell.MaxSupervisorStudents = postedCell.MaxSupervisorStudents;
                cell.MaxReviewerStudents = postedCell.MaxReviewerStudents;
            }
        }
    }

    private async Task<EmployeeWorkloadLimitsViewModel?> BuildViewModelAsync(
        Guid defenceSessionId,
        CancellationToken cancellationToken)
    {
        EmployeeWorkloadLimitsPageDto? page = await workloadLimitAdminService.GetPageAsync(
            defenceSessionId,
            cancellationToken);

        if (page is null)
        {
            return null;
        }

        return new EmployeeWorkloadLimitsViewModel
        {
            DefenceSessionId = page.DefenceSessionId,
            SessionLabel = page.SessionLabel,
            Groups = page.Groups.Select(group => new EmployeeWorkloadLimitGroupViewModel
            {
                StudyGroupId = group.StudyGroupId,
                Name = group.Name,
            }).ToList(),
            Rows = page.Rows.Select(row => new EmployeeWorkloadLimitRowViewModel
            {
                EmployeeId = row.EmployeeId,
                FullName = row.FullName,
                Email = row.Email,
                Cells = row.Cells.Select(cell => new EmployeeWorkloadLimitCellViewModel
                {
                    StudyGroupId = cell.StudyGroupId,
                    MaxSupervisorStudents = cell.MaxSupervisorStudents ?? 0,
                    MaxReviewerStudents = cell.MaxReviewerStudents ?? 0,
                    ConfirmedSupervisorCount = cell.ConfirmedSupervisorCount,
                    ReviewerAssignmentCount = cell.ReviewerAssignmentCount,
                }).ToList(),
            }).ToList(),
        };
    }
}
