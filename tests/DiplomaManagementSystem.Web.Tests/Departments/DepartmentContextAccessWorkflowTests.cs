using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class DepartmentContextAccessWorkflowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EnsureSelectedDepartment_Authorized_DoesNotReplaceSelection(bool employee)
    {
        Guid user = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        IDepartmentAuthorizationService authorization = DispatchProxy.Create<IDepartmentAuthorizationService, AuthorizationProxy>();
        AuthorizationProxy proxy = (AuthorizationProxy)(object)authorization;
        proxy.User = user;
        proxy.Department = department;
        proxy.Employee = employee;
        IDepartmentContext context = DispatchProxy.Create<IDepartmentContext, ContextProxy>();
        ((ContextProxy)(object)context).Department = department;
        DepartmentContextService service = new(context, null!, authorization, null!,
            Options.Create(new FeatureFlagsOptions { MultiTenant = true }), Options.Create(new OrganizationOptions()));
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, RoleNames.Admin)], "test")),
        };

        var result = employee
            ? await service.EnsureEmployeeContextAsync(http, user)
            : await service.EnsureAdminContextAsync(http, user);

        Assert.Null(result);
        Assert.True(proxy.Called);
    }

    public class ContextProxy : DispatchProxy
    {
        public Guid Department { get; set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal("get_CurrentDepartmentId", method!.Name);
            return (Guid?)Department;
        }
    }

    public class AuthorizationProxy : DispatchProxy
    {
        public Guid User { get; set; }
        public Guid Department { get; set; }
        public bool Employee { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(User, args![0]);
            if (!Employee)
            {
                Assert.Equal(nameof(IDepartmentAuthorizationService.GetAdminDepartmentIdsAsync), method!.Name);
                Called = true;
                return Task.FromResult<IReadOnlyList<Guid>>([Department]);
            }
            Assert.Equal(nameof(IDepartmentAuthorizationService.EnsureDepartmentEmployeeAccessAsync), method!.Name);
            Assert.Equal(Department, args[1]);
            Called = true;
            return Task.CompletedTask;
        }
    }
}
