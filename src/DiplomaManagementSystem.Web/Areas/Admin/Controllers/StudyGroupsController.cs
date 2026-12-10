using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Admin.StudyGroups.Contracts;
using DiplomaManagementSystem.Application.Admin.StudyGroups.Dtos;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Extensions;

using FluentValidation;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Areas.Admin.Controllers;

public sealed class StudyGroupsController(
    IStudyGroupAdminService studyGroupAdminService,
    ISpecialtyAdminService specialtyAdminService,
    IDefenceSessionService defenceSessionService,
    IValidator<StudyGroupFormDto> validator) : AdminControllerBase(defenceSessionService)
{
    [HttpGet]
    public async Task<IActionResult> Index(Guid defenceSessionId, CancellationToken cancellationToken)
    {
        string? sessionLabel = await GetSessionLabelAsync(defenceSessionId, cancellationToken);
        if (sessionLabel is null)
        {
            return NotFound();
        }

        DefenceSessionDetailsDto? details = await DefenceSessionService.GetDetailsAsync(defenceSessionId, cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        return View(new StudyGroupIndexViewModel
        {
            DefenceSessionId = defenceSessionId,
            SessionLabel = sessionLabel,
            CanManage = details.Status == Domain.Enums.DefenceSessionStatus.Active,
            Items = details.Groups
                .Select(group => new StudyGroupListItemViewModel
                {
                    Id = group.Id,
                    Name = group.Name,
                    Course = group.Course,
                    StudentCount = group.StudentCount,
                })
                .ToList(),
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(Guid defenceSessionId, CancellationToken cancellationToken)
    {
        string? sessionLabel = await GetSessionLabelAsync(defenceSessionId, cancellationToken);
        if (sessionLabel is null)
        {
            return NotFound();
        }

        IReadOnlyList<StudyGroupSpecialtyOptionViewModel> specialtyOptions =
            await LoadSpecialtyOptionsAsync(defenceSessionId, cancellationToken);

        return View("Form", new StudyGroupFormViewModel
        {
            DefenceSessionId = defenceSessionId,
            SessionLabel = sessionLabel,
            SpecialtyOptions = specialtyOptions,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudyGroupFormViewModel model, CancellationToken cancellationToken)
    {
        StudyGroupFormDto dto = ToDto(model);
        if (!await this.TryValidateFormAsync(validator, dto, cancellationToken))
        {
            model.SessionLabel = await GetSessionLabelAsync(model.DefenceSessionId, cancellationToken) ?? model.SessionLabel;
            model.SpecialtyOptions = await LoadSpecialtyOptionsAsync(model.DefenceSessionId, cancellationToken);
            return View("Form", model);
        }

        try
        {
            await studyGroupAdminService.CreateAsync(dto, cancellationToken);
            return RedirectToSessionDetails(model.DefenceSessionId);
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.SessionLabel = await GetSessionLabelAsync(model.DefenceSessionId, cancellationToken) ?? model.SessionLabel;
            model.SpecialtyOptions = await LoadSpecialtyOptionsAsync(model.DefenceSessionId, cancellationToken);
            return View("Form", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        StudyGroupFormViewModel? model = await BuildFormViewModelAsync(id, cancellationToken);
        return model is null ? NotFound() : View("Form", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, StudyGroupFormViewModel model, CancellationToken cancellationToken)
    {
        model.Id = id;
        StudyGroupFormDto dto = ToDto(model);
        if (!await this.TryValidateFormAsync(validator, dto, cancellationToken))
        {
            model.SessionLabel = await GetSessionLabelAsync(model.DefenceSessionId, cancellationToken) ?? model.SessionLabel;
            model.SpecialtyOptions = await LoadSpecialtyOptionsAsync(model.DefenceSessionId, cancellationToken);
            return View("Form", model);
        }

        try
        {
            await studyGroupAdminService.UpdateAsync(id, dto, cancellationToken);
            return RedirectToSessionDetails(model.DefenceSessionId);
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.SessionLabel = await GetSessionLabelAsync(model.DefenceSessionId, cancellationToken) ?? model.SessionLabel;
            model.SpecialtyOptions = await LoadSpecialtyOptionsAsync(model.DefenceSessionId, cancellationToken);
            return View("Form", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        StudyGroupDeleteViewModel? model = await BuildDeleteViewModelAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(Guid id, CancellationToken cancellationToken)
    {
        StudyGroupDeleteViewModel? existing = await BuildDeleteViewModelAsync(id, cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        try
        {
            await studyGroupAdminService.DeleteAsync(id, cancellationToken);
            return RedirectToGroups(existing.DefenceSessionId);
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(existing);
        }
    }

    private async Task<StudyGroupFormViewModel?> BuildFormViewModelAsync(Guid id, CancellationToken cancellationToken)
    {
        StudyGroupFormDto? dto = await studyGroupAdminService.GetForEditAsync(id, cancellationToken);
        if (dto is null)
        {
            return null;
        }

        string? sessionLabel = dto.SessionLabel;
        if (sessionLabel is null)
        {
            sessionLabel = await GetSessionLabelAsync(dto.DefenceSessionId, cancellationToken);
            if (sessionLabel is null)
            {
                return null;
            }
        }

        IReadOnlyList<StudyGroupSpecialtyOptionViewModel> specialtyOptions =
            await LoadSpecialtyOptionsAsync(dto.DefenceSessionId, cancellationToken);

        return new StudyGroupFormViewModel
        {
            Id = dto.Id,
            Name = dto.Name,
            Course = dto.Course,
            DefenceSessionId = dto.DefenceSessionId,
            SessionLabel = sessionLabel,
            SpecialtyId = dto.SpecialtyId,
            StudyForm = dto.StudyForm,
            SpecialtyOptions = specialtyOptions,
        };
    }

    private async Task<IReadOnlyList<StudyGroupSpecialtyOptionViewModel>> LoadSpecialtyOptionsAsync(
        Guid defenceSessionId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<SpecialtyOptionDto> options =
            await specialtyAdminService.GetActiveOptionsForSessionAsync(defenceSessionId, cancellationToken);

        return options
            .Select(option => new StudyGroupSpecialtyOptionViewModel
            {
                Id = option.Id,
                Label = option.Label,
            })
            .ToList();
    }

    private async Task<StudyGroupDeleteViewModel?> BuildDeleteViewModelAsync(Guid id, CancellationToken cancellationToken)
    {
        StudyGroupListItemDto? item = await studyGroupAdminService.GetListItemAsync(id, cancellationToken);

        return item is null
            ? null
            : new StudyGroupDeleteViewModel
            {
                Id = item.Id,
                Name = item.Name,
                DefenceSessionId = item.DefenceSessionId,
                SessionLabel = item.SessionLabel,
                StudentCount = item.StudentCount,
            };
    }

    private RedirectToActionResult RedirectToGroups(Guid defenceSessionId) =>
        RedirectToAction(nameof(Index), new { defenceSessionId });

    private RedirectToActionResult RedirectToSessionDetails(Guid defenceSessionId) =>
        RedirectToGroups(defenceSessionId);

    private static StudyGroupFormDto ToDto(StudyGroupFormViewModel model) =>
        new(model.Id, model.DefenceSessionId, model.Name, model.SpecialtyId, model.StudyForm, model.Course);
}
