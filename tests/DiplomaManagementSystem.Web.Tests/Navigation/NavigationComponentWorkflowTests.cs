using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Models.Shared;
using DiplomaManagementSystem.Web.ViewComponents;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class NavigationComponentWorkflowTests
{
    [Theory]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, true, true)]
    public void SuperAdminNav_FeatureRoleAndPreview_ControlsVisibility(
        bool enabled, bool authenticated, bool hasRole, bool previewAllowed)
    {
        IAdminPreviewService preview = DispatchProxy.Create<IAdminPreviewService, PreviewProxy>();
        ((PreviewProxy)(object)preview).Allowed = previewAllowed;
        SuperAdminNavViewComponent component = new(preview, Options.Create(new FeatureFlagsOptions { MultiTenant = enabled }))
        {
            ViewComponentContext = ComponentContext(authenticated, hasRole ? RoleNames.SuperAdmin : RoleNames.Student),
        };

        IViewComponentResult result = component.Invoke();

        if (enabled && authenticated && hasRole && previewAllowed)
        {
            Assert.IsType<ViewViewComponentResult>(result);
        }
        else
        {
            Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(result).Content);
        }
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task StudentNav_IdentityAndRole_QueryOnlyForValidStudent(bool validId, bool studentRole)
    {
        Guid id = Guid.NewGuid();
        IDefenceSessionQueries queries = DispatchProxy.Create<IDefenceSessionQueries, QueryProxy>();
        QueryProxy proxy = (QueryProxy)(object)queries;
        proxy.Id = id;
        IAdminPreviewService preview = DispatchProxy.Create<IAdminPreviewService, PreviewProxy>();
        StudentNavViewComponent component = new(queries, preview)
        {
            ViewComponentContext = ComponentContext(true, studentRole ? RoleNames.Student : RoleNames.Employee,
                validId ? id.ToString() : "invalid"),
        };

        IViewComponentResult result = await component.InvokeAsync();

        Assert.Equal(validId && studentRole, proxy.Called);
        if (validId && studentRole)
        {
            WorkNavViewModel model = Assert.IsType<WorkNavViewModel>(Assert.IsType<ViewViewComponentResult>(result).ViewData!.Model);
            Assert.Null(model.SessionType);
        }
        else
        {
            Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(result).Content);
        }
    }

    private static ViewComponentContext ComponentContext(bool authenticated, string role, string? id = null)
    {
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Role, role), new Claim(ClaimTypes.NameIdentifier, id ?? Guid.NewGuid().ToString())],
                authenticated ? "test" : null)),
        };
        return new ViewComponentContext { ViewContext = new ViewContext { HttpContext = http } };
    }

    public class PreviewProxy : DispatchProxy
    {
        public bool Allowed { get; set; } = true;

        protected override object Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            nameof(IAdminPreviewService.IsAdmin) => !Allowed,
            nameof(IAdminPreviewService.HasImpersonation) => false,
            nameof(IAdminPreviewService.GetMode) => AdminPreviewMode.Admin,
            _ => throw new NotSupportedException(method.Name),
        };
    }

    public class QueryProxy : DispatchProxy
    {
        public Guid Id { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDefenceSessionQueries.FindForStudentAsync), method!.Name);
            Assert.Equal(Id, args![0]);
            Called = true;
            return Task.FromResult<DefenceSessionSummary?>(null);
        }
    }
}
