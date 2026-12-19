using DiplomaManagementSystem.Application.AdminPreview;
using DiplomaManagementSystem.Application.AdminPreview.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.AdminPreview;

public sealed class AdminPreviewLookupBoundaryTests
{
    [Fact]
    public async Task Find_WhenUserExists_MapsIdentityWithoutTracking()
    {
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using ApplicationDbContext db = new(options);
        Guid id = Guid.NewGuid();
        db.Users.Add(new ApplicationUser { Id = id, FullName = "Тест", Email = "test@example.invalid", UserKind = UserKind.Employee });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ChangeTracker.Clear();

        AdminPreviewUserProfile? profile = await new AdminPreviewUserLookup(db).FindAsync(id, TestContext.Current.CancellationToken);

        Assert.NotNull(profile);
        Assert.Equal(id, profile.Id);
        Assert.Equal("test@example.invalid", profile.Email);
        Assert.Equal(UserKind.Employee, profile.UserKind);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Null(await new AdminPreviewUserLookup(db).FindAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
    }
}

public sealed class SecretaryAccessMappingTests
{
    [Fact]
    public async Task GetAccessibleSessions_UsesCurrentUserAndFormatsOnlyReturnedSessions()
    {
        Guid user = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        RecordingQueries queries = new() { AllowedUser = user, Rows = [new(session, 2026, DefenceSessionType.Bachelor, 2)] };
        SecretaryAccessService service = new(queries);

        var result = await service.GetAccessibleSessionsAsync(user, TestContext.Current.CancellationToken);

        var item = Assert.Single(result);
        Assert.Equal(session, item.Id);
        Assert.Equal(SecretarySessionLabel.Format(2026, DefenceSessionType.Bachelor, 2), item.Label);
        Assert.Equal(user, queries.RequestedUser);
        Assert.Empty(await service.GetAccessibleSessionsAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
    }

    private sealed class RecordingQueries : IAnnualRoleQueries
    {
        public Guid AllowedUser { get; init; }
        public Guid RequestedUser { get; private set; }
        public List<SecretarySessionRow> Rows { get; init; } = [];
        public Task<List<SecretarySessionRow>> ListAccessibleSecretarySessionsAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            RequestedUser = userId;
            return Task.FromResult(userId == AllowedUser ? Rows : []);
        }
        public Task<List<Guid>> GetSessionIdsAsync(Guid employeeId, AnnualRoleType roleType, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> HasRoleForSessionAsync(Guid employeeId, Guid defenceSessionId, AnnualRoleType roleType, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> CanAccessSessionAsSecretaryAsync(Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Guid?> GetEmployeeIdForSessionRoleAsync(Guid defenceSessionId, AnnualRoleType roleType, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
