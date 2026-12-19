using System.Reflection;

using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class DefenceSessionDetailsBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DetailsAndEdit_UnknownSession_ReturnNotFound(bool edit)
    {
        IDefenceSessionService service = DispatchProxy.Create<IDefenceSessionService, SessionProxy>();
        ((SessionProxy)(object)service).Edit = edit;
        DefenceSessionsController controller = new(service, null!);

        IActionResult result = edit
            ? await controller.Edit(Guid.Empty, CancellationToken.None)
            : await controller.Details(Guid.Empty, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Details_ArchivedSession_MapsGroupsAndCounts()
    {
        Guid id = Guid.NewGuid();
        IDefenceSessionService service = DispatchProxy.Create<IDefenceSessionService, SessionProxy>();
        ((SessionProxy)(object)service).Id = id;
        DefenceSessionsController controller = new(service, null!);

        ViewResult result = Assert.IsType<ViewResult>(await controller.Details(id, CancellationToken.None));
        var model = Assert.IsType<DefenceSessionDetailsViewModel>(result.Model);
        Assert.Equal(id, model.Id);
        Assert.Equal(DefenceSessionStatus.Archived, model.Status);
        Assert.Equal(3, Assert.Single(model.Groups).StudentCount);
    }

    public class SessionProxy : DispatchProxy
    {
        public Guid Id { get; set; }

        public bool Edit { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Id, args![0]);
            if (Edit)
            {
                Assert.Equal(nameof(IDefenceSessionService.GetForEditAsync), method!.Name);
                return Task.FromResult<DefenceSessionFormDto?>(null);
            }

            Assert.Equal(nameof(IDefenceSessionService.GetDetailsAsync), method!.Name);
            return Task.FromResult<DefenceSessionDetailsDto?>(Id == Guid.Empty ? null :
                new DefenceSessionDetailsDto(Id, 2026, DefenceSessionType.Master, 1, DefenceSessionStatus.Archived,
                    [new StudyGroupItemDto(Guid.NewGuid(), "Group", 2, 3)], 3));
        }
    }
}
