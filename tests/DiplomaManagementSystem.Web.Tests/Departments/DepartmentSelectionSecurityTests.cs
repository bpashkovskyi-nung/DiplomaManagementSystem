using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class DepartmentSelectionSecurityTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetDepartment_UnassignedUser_DoesNotWriteSelection(bool admin)
    {
        var authorization = new FakeDepartmentAuthorizationService();
        var service = new DepartmentContextService(
            new NoSelection(), null!, authorization, null!,
            Options.Create(new FeatureFlagsOptions { MultiTenant = true }),
            Options.Create(new OrganizationOptions()));
        var http = new DefaultHttpContext();

        await Assert.ThrowsAsync<DomainException>(() => admin
            ? service.SetAdminDepartmentAsync(http, Guid.NewGuid(), Guid.NewGuid())
            : service.SetEmployeeDepartmentAsync(http, Guid.NewGuid(), Guid.NewGuid()));

        Assert.False(http.Response.Headers.ContainsKey("Set-Cookie"));
    }

    private sealed class NoSelection : DiplomaManagementSystem.Application.Departments.Contracts.IDepartmentContext
    {
        public Guid? CurrentDepartmentId => null;
        public bool IsSuperAdminImpersonating => false;
    }
}
