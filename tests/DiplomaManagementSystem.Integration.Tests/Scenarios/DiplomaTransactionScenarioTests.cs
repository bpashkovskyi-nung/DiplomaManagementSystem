using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Integration.Tests.Web;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class DiplomaTransactionScenarioTests(PostgreSqlFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_TransactionCommitOrDispose_PersistsOnlyCommittedChanges(bool commit)
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IApplicationDbContext database = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            await using IApplicationDbTransaction transaction = await database.BeginTransactionAsync();
            database.DiplomaComments.Add(new DiplomaComment
            {
                Id = firstId,
                DiplomaId = scenario.DiplomaId,
                AuthorId = scenario.StudentId,
                Body = "First transaction comment",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await database.SaveChangesAsync();
            database.DiplomaComments.Add(new DiplomaComment
            {
                Id = secondId,
                DiplomaId = scenario.DiplomaId,
                AuthorId = scenario.SupervisorId,
                Body = "Second transaction comment",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await database.SaveChangesAsync();
            await using (AsyncServiceScope reader = provider.CreateAsyncScope())
            {
                IApplicationDbContext readDatabase = reader.ServiceProvider.GetRequiredService<IApplicationDbContext>();
                Assert.False(await readDatabase.DiplomaComments.AsNoTracking()
                    .AnyAsync(comment => comment.Id == firstId || comment.Id == secondId));
            }

            if (commit)
            {
                await transaction.CommitAsync();
            }
        }

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IApplicationDbContext database = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            List<Guid> persisted = await database.DiplomaComments.AsNoTracking()
                .Where(comment => comment.Id == firstId || comment.Id == secondId)
                .Select(comment => comment.Id).ToListAsync();
            Assert.Equal(commit ? 2 : 0, persisted.Count);
        }
    }
}
