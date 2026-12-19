using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class DepartmentSelectorWorkflowTests
{
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public async Task Invoke_TenantAndOptions_ShowOnlyUsefulSelector(bool enabled, int count)
    {
        Guid user = Guid.NewGuid();
        Guid selected = Guid.NewGuid();
        IDepartmentContextService service = DispatchProxy.Create<IDepartmentContextService, OptionsProxy>();
        OptionsProxy proxy = (OptionsProxy)(object)service;
        proxy.User = user;
        proxy.Selected = selected;
        proxy.Count = count;
        IDepartmentContext context = DispatchProxy.Create<IDepartmentContext, OptionsProxy>();
        ((OptionsProxy)(object)context).Selected = selected;
        DepartmentSelectorViewComponent component = new(service, context, Options.Create(new FeatureFlagsOptions { MultiTenant = enabled }))
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(
                            [new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim(ClaimTypes.Role, RoleNames.Employee)], "test")),
                    },
                },
            },
        };

        IViewComponentResult result = await component.InvokeAsync("Employee");
        Assert.Equal(enabled, proxy.Called);
        if (!enabled || count <= 1)
        {
            Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(result).Content);
        }
        else
        {
            DepartmentSelectorViewModel model = Assert.IsType<DepartmentSelectorViewModel>(Assert.IsType<ViewViewComponentResult>(result).ViewData!.Model);
            Assert.Equal(selected, model.SelectedDepartmentId);
            Assert.Equal(selected.ToString(), Assert.Single(model.Departments.Where(d => d.Selected)).Value);
        }
    }

    public class OptionsProxy : DispatchProxy
    {
        public Guid User { get; set; }
        public Guid Selected { get; set; }
        public int Count { get; set; }
        public bool Called { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "get_CurrentDepartmentId")
            {
                return (Guid?)Selected;
            }
            Assert.Equal(nameof(IDepartmentContextService.GetEmployeeSelectOptionsAsync), method.Name);
            Assert.Equal(User, args![0]);
            Called = true;
            List<DepartmentSelectOption> options = [new(Selected, "Selected")];
            if (Count > 1)
            {
                options.Add(new(Guid.NewGuid(), "Other"));
            }
            return Task.FromResult<IReadOnlyList<DepartmentSelectOption>>(options);
        }
    }
}
