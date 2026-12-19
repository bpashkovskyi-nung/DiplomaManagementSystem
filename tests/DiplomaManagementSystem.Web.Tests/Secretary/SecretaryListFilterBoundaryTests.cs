using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Secretary.Controllers;
using DiplomaManagementSystem.Web.Secretary;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class SecretaryListFilterBoundaryTests
{
    [Fact]
    public async Task Index_MissingSessionPage_RedirectsToSelectionWithScopedFilters()
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        ISecretarySessionService sessions = DispatchProxy.Create<ISecretarySessionService, ListProxy>();
        ISecretaryAccessService access = DispatchProxy.Create<ISecretaryAccessService, ListProxy>();
        ISecretaryDiplomaListService list = DispatchProxy.Create<ISecretaryDiplomaListService, ListProxy>();
        foreach (ListProxy proxy in new[] { (ListProxy)(object)sessions, (ListProxy)(object)access, (ListProxy)(object)list })
        {
            proxy.Actor = actor;
            proxy.Session = session;
            proxy.Supervisor = supervisor;
        }

        DiplomasController controller = new(sessions, access, list, null!, null!, null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test"))
                }
            }
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Index(
            DiplomaLifecycleStatus.DocumentsInProgress, AdmissionStep.ExternalReview, null, true, null, null,
            true, false, null, "Student", CancellationToken.None, supervisorId: supervisor));

        Assert.Equal("Select", result.ActionName);
        Assert.Equal("Session", result.ControllerName);
    }

    public class ListProxy : DispatchProxy
    {
        public Guid Actor { get; set; }

        public Guid Session { get; set; }

        public Guid Supervisor { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case nameof(ISecretarySessionService.GetSelectedSessionId):
                    return Session;
                case nameof(ISecretaryAccessService.CanAccessSessionAsync):
                    Assert.Equal(Actor, args![0]);
                    Assert.Equal(Session, args[1]);
                    return Task.FromResult(true);
                case nameof(ISecretaryDiplomaListService.GetListAsync):
                    Assert.Equal(Session, args![0]);
                    DiplomaListFilterDto filter = Assert.IsType<DiplomaListFilterDto>(args[1]);
                    Assert.Equal(Supervisor, filter.SupervisorId);
                    Assert.Equal(AdmissionStep.ExternalReview, filter.CurrentAdmissionStep);
                    Assert.Equal("Student", filter.Search);
                    return Task.FromResult<DiplomaListPageDto?>(null);
                default:
                    throw new NotSupportedException(method.Name);
            }
        }
    }
}
