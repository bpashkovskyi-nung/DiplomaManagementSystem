using DiplomaManagementSystem.Application.Admin.AnnualRoles.Contracts;
using DiplomaManagementSystem.Application.Admin.AnnualRoles.Dtos;
using DiplomaManagementSystem.Application.Admin.ExaminationCommission.Contracts;
using DiplomaManagementSystem.Application.Admin.ExaminationCommission.Dtos;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using FluentValidation;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class CommissionFailureTests
{
    [Fact]
    public async Task SaveCommission_InvalidFormAndMissingSession_DoesNotSave()
    {
        CommissionService service = new();
        AnnualRolesController controller = new(new MissingPage(), service, null!, new InlineValidator<AssignAnnualRoleDto>(), new RejectCommission());

        IActionResult result = await controller.SaveCommission(new ExaminationCommissionFormViewModel
        {
            DefenceSessionId = Guid.NewGuid(),
        }, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.False(service.Saved);
    }

    private sealed class RejectCommission : AbstractValidator<SaveExaminationCommissionDto>
    {
        public RejectCommission() => RuleFor(dto => dto.DefenceSessionId).Must(_ => false).WithMessage("Некоректна сесія.");
    }

    private sealed class MissingPage : IAnnualRoleService
    {
        public Task<AnnualRolesPageDto?> GetPageAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<AnnualRolesPageDto?>(null);
        public Task AssignAsync(AssignAnnualRoleDto request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class CommissionService : IExaminationCommissionService
    {
        public bool Saved { get; private set; }
        public Task<ExaminationCommissionEditorDto?> GetEditorAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SaveAsync(SaveExaminationCommissionDto request, CancellationToken cancellationToken = default)
        {
            Saved = true;
            return Task.CompletedTask;
        }
    }
}
