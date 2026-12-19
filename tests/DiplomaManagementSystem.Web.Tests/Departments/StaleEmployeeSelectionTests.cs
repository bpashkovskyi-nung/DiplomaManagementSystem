using System.Reflection;

using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class StaleEmployeeSelectionTests
{
    [Fact]
    public async Task EnsureEmployeeContext_RevokedDepartment_ClearsSelectionAndForbidsWithoutAssignments()
    {
        Guid user = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        IDepartmentAuthorizationService auth = DispatchProxy.Create<IDepartmentAuthorizationService, StaleProxy>();
        IDepartmentContext context = DispatchProxy.Create<IDepartmentContext, StaleProxy>();
        IDepartmentSessionService session = DispatchProxy.Create<IDepartmentSessionService, StaleProxy>();
        foreach (StaleProxy proxy in new[] { (StaleProxy)(object)auth, (StaleProxy)(object)context, (StaleProxy)(object)session })
        {
            proxy.User = user;
            proxy.Department = department;
        }
        DepartmentContextService service = new(context, session, auth, null!,
            Options.Create(new FeatureFlagsOptions { MultiTenant = true }), Options.Create(new OrganizationOptions()));

        Assert.IsType<ForbidResult>(await service.EnsureEmployeeContextAsync(new DefaultHttpContext(), user));
        Assert.True(((StaleProxy)(object)session).Cleared);
        Assert.True(((StaleProxy)(object)auth).Listed);
    }

    public class StaleProxy : DispatchProxy
    {
        public Guid User { get; set; }
        public Guid Department { get; set; }
        public bool Cleared { get; private set; }
        public bool Listed { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case "get_CurrentDepartmentId":
                    return (Guid?)Department;
                case nameof(IDepartmentAuthorizationService.EnsureDepartmentEmployeeAccessAsync):
                    Assert.Equal(User, args![0]);
                    Assert.Equal(Department, args[1]);
                    return Task.FromException(new DomainException("revoked"));
                case nameof(IDepartmentAuthorizationService.GetEmployeeDepartmentIdsAsync):
                    Assert.Equal(User, args![0]);
                    Listed = true;
                    return Task.FromResult<IReadOnlyList<Guid>>([]);
                case nameof(IDepartmentSessionService.ClearSelectedDepartment):
                    Cleared = true;
                    return null;
                default:
                    throw new NotSupportedException(method.Name);
            }
        }
    }
}
