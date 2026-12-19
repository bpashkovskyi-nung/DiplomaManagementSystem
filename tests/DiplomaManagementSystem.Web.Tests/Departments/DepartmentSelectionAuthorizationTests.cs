using System.Reflection;

using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class DepartmentSelectionAuthorizationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetAdminDepartment_UnassignedTenant_RequiresExplicitAuthorization(bool allowed)
    {
        Guid user = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        IDepartmentAuthorizationService authorization = DispatchProxy.Create<IDepartmentAuthorizationService, AuthorizationProxy>();
        AuthorizationProxy auth = (AuthorizationProxy)(object)authorization;
        auth.User = user;
        auth.Department = department;
        auth.Allowed = allowed;
        IDepartmentSessionService session = DispatchProxy.Create<IDepartmentSessionService, SessionProxy>();
        SessionProxy selected = (SessionProxy)(object)session;
        selected.Department = department;
        IDepartmentContext context = DispatchProxy.Create<IDepartmentContext, ContextProxy>();
        DepartmentContextService service = new(context, session, authorization, null!,
            Options.Create(new FeatureFlagsOptions { MultiTenant = true }), Options.Create(new OrganizationOptions()));

        if (allowed)
        {
            await service.SetAdminDepartmentAsync(new DefaultHttpContext(), user, department);
        }
        else
        {
            await Assert.ThrowsAsync<DomainException>(() => service.SetAdminDepartmentAsync(new DefaultHttpContext(), user, department));
        }
        Assert.True(auth.Checked);
        Assert.Equal(allowed, selected.Called);
    }

    public class ContextProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            "get_IsSuperAdminImpersonating" => false,
            _ => throw new NotSupportedException(method.Name),
        };
    }

    public class AuthorizationProxy : DispatchProxy
    {
        public Guid User { get; set; }
        public Guid Department { get; set; }
        public bool Allowed { get; set; }
        public bool Checked { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(User, args![0]);
            switch (method!.Name)
            {
                case nameof(IDepartmentAuthorizationService.GetAdminDepartmentIdsAsync):
                    return Task.FromResult<IReadOnlyList<Guid>>([]);
                case nameof(IDepartmentAuthorizationService.EnsureDepartmentAdminAccessAsync):
                    Assert.Equal(Department, args[1]);
                    Checked = true;
                    return Allowed ? Task.CompletedTask : Task.FromException(new DomainException("denied"));
                case nameof(IDepartmentAuthorizationService.IsSuperAdminAsync):
                    return Task.FromResult(false);
                default:
                    throw new NotSupportedException(method.Name);
            }
        }
    }

    public class SessionProxy : DispatchProxy
    {
        public Guid Department { get; set; }
        public bool Called { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDepartmentSessionService.SetSelectedDepartment), method!.Name);
            Assert.Equal(Department, args![1]);
            Called = true;
            return null;
        }
    }
}
