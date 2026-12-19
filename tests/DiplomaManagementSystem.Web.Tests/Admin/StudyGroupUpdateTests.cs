using DiplomaManagementSystem.Application.Admin.StudyGroups.Contracts;
using DiplomaManagementSystem.Application.Admin.StudyGroups.Dtos;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using FluentValidation;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class StudyGroupUpdateTests
{
    [Fact]
    public async Task Edit_ValidForm_UpdatesRouteIdAndRedirectsToSession()
    {
        Guid id = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        GroupService service = new();
        StudyGroupsController controller = new(service, null!, null!, new InlineValidator<StudyGroupFormDto>());
        StudyGroupFormViewModel model = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = sessionId,
            Name = "КН-26-1",
            SpecialtyId = Guid.NewGuid(),
            StudyForm = "Очна",
            Course = 2,
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Edit(id, model, CancellationToken.None));

        Assert.Equal(id, service.UpdatedId);
        Assert.Equal(new StudyGroupFormDto(id, sessionId, model.Name, model.SpecialtyId, model.StudyForm, 2), service.Updated);
        Assert.Equal(sessionId, result.RouteValues!["defenceSessionId"]);
    }

    private sealed class GroupService : IStudyGroupAdminService
    {
        public Guid? UpdatedId { get; private set; }
        public StudyGroupFormDto? Updated { get; private set; }
        public Task UpdateAsync(Guid id, StudyGroupFormDto dto, CancellationToken cancellationToken = default)
        {
            UpdatedId = id;
            Updated = dto;
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<StudyGroupListItemDto>> GetAllAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<StudyGroupFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<StudyGroupListItemDto?> GetListItemAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Guid> CreateAsync(StudyGroupFormDto dto, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
