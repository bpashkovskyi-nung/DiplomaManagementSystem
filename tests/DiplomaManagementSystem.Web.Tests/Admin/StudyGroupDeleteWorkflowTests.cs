using System.Reflection;

using DiplomaManagementSystem.Application.Admin.StudyGroups.Contracts;
using DiplomaManagementSystem.Application.Admin.StudyGroups.Dtos;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class StudyGroupDeleteWorkflowTests
{
    [Fact]
    public async Task DeleteConfirmed_ExistingGroup_RedirectsToItsSession()
    {
        Guid group = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        IStudyGroupAdminService service = DispatchProxy.Create<IStudyGroupAdminService, GroupProxy>();
        GroupProxy proxy = (GroupProxy)(object)service;
        proxy.Group = group;
        proxy.Session = session;
        StudyGroupsController controller = new(service, null!, null!, null!);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.DeleteConfirmed(group, CancellationToken.None));
        Assert.True(proxy.Deleted);
        Assert.Equal(nameof(StudyGroupsController.Index), result.ActionName);
        Assert.Equal(session, result.RouteValues!["defenceSessionId"]);
    }

    public class GroupProxy : DispatchProxy
    {
        public Guid Group { get; set; }
        public Guid Session { get; set; }
        public bool Deleted { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Group, args![0]);
            if (method!.Name == nameof(IStudyGroupAdminService.GetListItemAsync))
            {
                return Task.FromResult<StudyGroupListItemDto?>(new(Group, "Group", 4, Session, "Session", "Specialty", "Full", 12));
            }
            Assert.Equal(nameof(IStudyGroupAdminService.DeleteAsync), method.Name);
            Deleted = true;
            return Task.CompletedTask;
        }
    }
}
