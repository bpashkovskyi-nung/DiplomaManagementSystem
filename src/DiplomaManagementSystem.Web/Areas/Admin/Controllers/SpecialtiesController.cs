using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Contracts;
using DiplomaManagementSystem.Application.SuperAdmin.Specialties.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Extensions;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Areas.Admin.Controllers;

public sealed class SpecialtiesController(
    ISpecialtyAdminService specialtyAdminService,
    IDepartmentContext departmentContext,
    IDefenceSessionService defenceSessionService) : AdminControllerBase(defenceSessionService)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (departmentContext.CurrentDepartmentId is not Guid departmentId)
        {
            return RedirectToAction("Select", "Department");
        }

        IReadOnlyList<SpecialtyListItemDto> items =
            await specialtyAdminService.GetByDepartmentAsync(departmentId, cancellationToken);

        return View(new SpecialtyIndexViewModel
        {
            Items = items
                .Select(item => new SpecialtyListItemViewModel
                {
                    Id = item.Id,
                    Code = item.Code,
                    Name = item.Name,
                    IsActive = item.IsActive,
                    StudyGroupCount = item.StudyGroupCount,
                })
                .ToList(),
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        SpecialtyDetailsViewModel? model = await LoadDetailsAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        if (departmentContext.CurrentDepartmentId is not Guid departmentId)
        {
            return RedirectToAction("Select", "Department");
        }

        return View("Form", new SpecialtyFormViewModel { DepartmentId = departmentId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SpecialtyFormViewModel model, CancellationToken cancellationToken)
    {
        if (departmentContext.CurrentDepartmentId is not Guid departmentId)
        {
            return RedirectToAction("Select", "Department");
        }

        model.DepartmentId = departmentId;
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        try
        {
            Guid id = await specialtyAdminService.CreateAsync(
                new SpecialtyFormDto(null, departmentId, model.Code, model.Name, model.EducationalProgram),
                cancellationToken);
            AdminFlashMessages.SetSuccess(this, "Спеціальність додано.");
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Form", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        if (departmentContext.CurrentDepartmentId is not Guid departmentId)
        {
            return RedirectToAction("Select", "Department");
        }

        SpecialtyFormDto? dto = await specialtyAdminService.GetForEditAsync(id, cancellationToken);
        if (dto is null || dto.DepartmentId != departmentId)
        {
            return NotFound();
        }

        return View("Form", new SpecialtyFormViewModel
        {
            Id = dto.Id,
            DepartmentId = dto.DepartmentId,
            Code = dto.Code,
            Name = dto.Name,
            EducationalProgram = dto.EducationalProgram,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, SpecialtyFormViewModel model, CancellationToken cancellationToken)
    {
        if (departmentContext.CurrentDepartmentId is not Guid departmentId)
        {
            return RedirectToAction("Select", "Department");
        }

        model.Id = id;
        model.DepartmentId = departmentId;
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        try
        {
            SpecialtyFormDto? existing = await specialtyAdminService.GetForEditAsync(id, cancellationToken);
            if (existing is null || existing.DepartmentId != departmentId)
            {
                return NotFound();
            }

            await specialtyAdminService.UpdateAsync(
                id,
                new SpecialtyFormDto(id, departmentId, model.Code, model.Name, model.EducationalProgram),
                cancellationToken);
            AdminFlashMessages.SetSuccess(this, "Спеціальність оновлено.");
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Form", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        SpecialtyDetailsViewModel? model = await LoadDetailsAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(Guid id, CancellationToken cancellationToken)
    {
        if (departmentContext.CurrentDepartmentId is not Guid departmentId)
        {
            return RedirectToAction("Select", "Department");
        }

        SpecialtyListItemDto? specialty = await specialtyAdminService.GetByIdAsync(id, cancellationToken);
        if (specialty is null)
        {
            return NotFound();
        }

        SpecialtyFormDto? forEdit = await specialtyAdminService.GetForEditAsync(id, cancellationToken);
        if (forEdit is null || forEdit.DepartmentId != departmentId)
        {
            return NotFound();
        }

        try
        {
            await specialtyAdminService.DeleteAsync(id, cancellationToken);
            AdminFlashMessages.SetSuccess(this, "Спеціальність видалено.");
            return RedirectToAction(nameof(Index));
        }
        catch (DomainException ex)
        {
            AdminFlashMessages.SetError(this, ex.Message);
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    private async Task<SpecialtyDetailsViewModel?> LoadDetailsAsync(Guid id, CancellationToken cancellationToken)
    {
        if (departmentContext.CurrentDepartmentId is not Guid departmentId)
        {
            return null;
        }

        SpecialtyListItemDto? specialty = await specialtyAdminService.GetByIdAsync(id, cancellationToken);
        if (specialty is null)
        {
            return null;
        }

        SpecialtyFormDto? forEdit = await specialtyAdminService.GetForEditAsync(id, cancellationToken);
        if (forEdit is null || forEdit.DepartmentId != departmentId)
        {
            return null;
        }

        return new SpecialtyDetailsViewModel
        {
            Id = specialty.Id,
            Code = specialty.Code,
            Name = specialty.Name,
            EducationalProgram = forEdit.EducationalProgram,
            IsActive = specialty.IsActive,
            StudyGroupCount = specialty.StudyGroupCount,
            CreatedAt = specialty.CreatedAt,
        };
    }
}
