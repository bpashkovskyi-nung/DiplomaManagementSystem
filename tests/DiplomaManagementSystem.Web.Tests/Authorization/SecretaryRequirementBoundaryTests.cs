using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.Authorization;

using Microsoft.AspNetCore.Authorization;

namespace DiplomaManagementSystem.Web.Tests.Authorization;

public sealed class SecretaryRequirementBoundaryTests
{
    [Theory]
    [InlineData(false, true, true, false, false)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, true, false, true, false)]
    [InlineData(true, true, true, true, true)]
    public async Task Handle_RequiresAuthenticatedValidSecretary(
        bool authenticated, bool validId, bool secretary, bool queried, bool succeeds)
    {
        Guid id = Guid.NewGuid();
        ClaimsPrincipal user = new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, validId ? id.ToString() : "invalid")],
            authenticated ? "test" : null));
        SecretaryRequirement requirement = new();
        AuthorizationHandlerContext context = new([requirement], user, null);
        Access access = new(id, secretary);

        await new SecretaryAuthorizationHandler(access).HandleAsync(context);

        Assert.Equal(queried, access.Called);
        Assert.Equal(succeeds, context.HasSucceeded);
    }

    private sealed class Access(Guid expected, bool secretary) : ISecretaryAccessService
    {
        public bool Called { get; private set; }
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            Assert.Equal(expected, userId);
            Called = true;
            return Task.FromResult(secretary);
        }
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
