using System.Reflection;

using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class SuperAdminSelectionWorkflowTests
{
    [Fact]
    public async Task SetAdminDepartment_ImpersonatingSuperAdmin_StoresImpersonationFlag()
    {
        Guid user = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        IDepartmentAuthorizationService auth = DispatchProxy.Create<IDepartmentAuthorizationService, SelectionProxy>();
        IDepartmentContext context = DispatchProxy.Create<IDepartmentContext, SelectionProxy>();
        IDepartmentSessionService session = DispatchProxy.Create<IDepartmentSessionService, SelectionProxy>();
        foreach (SelectionProxy proxy in new[] { (SelectionProxy)(object)auth, (SelectionProxy)(object)context, (SelectionProxy)(object)session })
        {
            proxy.User = user;
            proxy.Department = department;
        }
        DepartmentContextService service = new(context, session, auth, null!,
            Options.Create(new FeatureFlagsOptions { MultiTenant = true }), Options.Create(new OrganizationOptions()));

        await service.SetAdminDepartmentAsync(new DefaultHttpContext(), user, department);

        Assert.True(((SelectionProxy)(object)session).Selected);
    }

    public class SelectionProxy : DispatchProxy
    {
        public Guid User { get; set; }
        public Guid Department { get; set; }
        public bool Selected { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case "get_IsSuperAdminImpersonating":
                    return true;
                case nameof(IDepartmentAuthorizationService.GetAdminDepartmentIdsAsync):
                    Assert.Equal(User, args![0]);
                    return Task.FromResult<IReadOnlyList<Guid>>([]);
                case nameof(IDepartmentAuthorizationService.IsSuperAdminAsync):
                    Assert.Equal(User, args![0]);
                    return Task.FromResult(true);
                case nameof(IDepartmentSessionService.SetSelectedDepartment):
                    Assert.Equal(Department, args![1]);
                    Assert.Equal(true, args[2]);
                    Selected = true;
                    return null;
                default:
                    throw new NotSupportedException(method.Name);
            }
        }
    }
}
