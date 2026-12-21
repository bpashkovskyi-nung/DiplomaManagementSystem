using DiplomaManagementSystem.Application.Identity;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Web.Tests.Support;

internal sealed class PreviewTestUserManager(bool hasRole = true) : UserManager<ApplicationUser>(
    new UnusedStore(),
    Microsoft.Extensions.Options.Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(),
    [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!,
    NullLogger<UserManager<ApplicationUser>>.Instance)
{
    public override Task<ApplicationUser?> FindByIdAsync(string userId) =>
        Task.FromResult<ApplicationUser?>(new ApplicationUser { Id = Guid.Parse(userId) });

    public override Task<bool> IsInRoleAsync(ApplicationUser user, string role) => Task.FromResult(hasRole);

    private sealed class UnusedStore : IUserStore<ApplicationUser>
    {
        public void Dispose() { }
        public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task SetUserNameAsync(ApplicationUser user, string? name, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task SetNormalizedUserNameAsync(ApplicationUser user, string? name, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ApplicationUser?> FindByIdAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ApplicationUser?> FindByNameAsync(string name, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
