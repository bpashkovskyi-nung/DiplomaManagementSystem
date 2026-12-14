using DiplomaManagementSystem.Application.Admin.ActivityLog.Dtos;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class AuditLogQueriesScenarioTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task GetPageAsync_AppliesFiltersSearchJoinsAndPageBounds()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        ServiceProvider provider = fixture.CreateProvider();
        try
        {
            IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
            string marker = Guid.NewGuid().ToString("N");
            Guid missingActorEntityId = Guid.NewGuid();
            DateTimeOffset first = new(2040, 1, 10, 12, 0, 0, TimeSpan.Zero);

            await using (AsyncServiceScope seedScope = provider.CreateAsyncScope())
            {
                IApplicationDbContext dbContext = seedScope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
                dbContext.AuditLogs.AddRange(
                    new AuditLog
                    {
                        Id = Guid.NewGuid(),
                        EntityType = "UniqueEntity",
                        EntityId = Guid.NewGuid(),
                        Action = "UniqueAction",
                        OldValue = "before-marker",
                        NewValue = $"after-{marker}",
                        PerformedById = scenario.SupervisorId,
                        PerformedAt = first,
                        DefenceSessionId = scenario.SessionId,
                    },
                    new AuditLog
                    {
                        Id = Guid.NewGuid(),
                        EntityType = "SecondEntity",
                        EntityId = missingActorEntityId,
                        Action = "SecondAction",
                        ActorNameSnapshot = "Legacy Actor",
                        PerformedAt = first.AddDays(1),
                    },
                    new AuditLog
                    {
                        Id = Guid.NewGuid(),
                        EntityType = "ThirdEntity",
                        EntityId = Guid.NewGuid(),
                        Action = "ThirdAction",
                        PerformedAt = first.AddDays(2),
                    });
                await dbContext.SaveChangesAsync();
            }

            await using AsyncServiceScope queryScope = provider.CreateAsyncScope();
            IServiceProvider services = queryScope.ServiceProvider;
            IAuditLogQueries queries = services.GetRequiredService<IAuditLogQueries>();
            Guid departmentId = services.GetRequiredService<IDepartmentContext>().CurrentDepartmentId!.Value;

            ActivityLogPageDto filtered = await queries.GetPageAsync(
                departmentId,
                includeUnscoped: false,
                new ActivityLogFilterDto(
                    new DateOnly(2040, 1, 10),
                    new DateOnly(2040, 1, 10),
                    scenario.SessionId,
                    scenario.SupervisorId,
                    "UniqueAction",
                    "UniqueEntity",
                    marker,
                    Page: 0));

            ActivityLogItemDto row = Assert.Single(filtered.Items);
            Assert.Equal(1, filtered.Page);
            Assert.Equal("Supervisor One", row.ActorName);
            Assert.Contains("supervisor.", row.ActorEmail, StringComparison.Ordinal);
            Assert.NotNull(row.SessionLabel);
            Assert.Equal("UniqueAction", row.Action);
            Assert.Contains(filtered.Sessions, option => option.Id == scenario.SessionId);
            Assert.Contains(filtered.Actors, option => option.Id == scenario.SupervisorId);
            Assert.Contains(filtered.Actions, action => action == "UniqueAction");
            Assert.Contains(filtered.EntityTypes, entityType => entityType == "UniqueEntity");
            Assert.True(filtered.TotalAuditRows >= 3);

            ActivityLogPageDto oldValueMatch = await queries.GetPageAsync(
                departmentId, true, new ActivityLogFilterDto(Search: "before-marker"));
            Assert.Single(oldValueMatch.Items);

            ActivityLogPageDto newValueMatch = await queries.GetPageAsync(
                departmentId, true, new ActivityLogFilterDto(Search: marker));
            Assert.Single(newValueMatch.Items);

            ActivityLogPageDto idMatch = await queries.GetPageAsync(
                departmentId, true, new ActivityLogFilterDto(Search: missingActorEntityId.ToString("D")));
            Assert.Contains(idMatch.Items, item => item.EntityId == missingActorEntityId);

            ActivityLogPageDto actorNameMatch = await queries.GetPageAsync(
                departmentId, true, new ActivityLogFilterDto(Search: "Supervisor One"));
            Assert.Contains(actorNameMatch.Items, item => item.PerformedById == scenario.SupervisorId);

            ActivityLogPageDto emailMatch = await queries.GetPageAsync(
                departmentId, true, new ActivityLogFilterDto(Search: "supervisor."));
            Assert.Contains(emailMatch.Items, item => item.PerformedById == scenario.SupervisorId);

            ActivityLogPageDto legacyActor = await queries.GetPageAsync(
                departmentId, true, new ActivityLogFilterDto(Action: "SecondAction"));
            Assert.Equal("Legacy Actor", Assert.Single(legacyActor.Items).ActorName);

            ActivityLogPageDto unknownActor = await queries.GetPageAsync(
                departmentId, true, new ActivityLogFilterDto(Action: "ThirdAction"));
            ActivityLogItemDto unknownActorItem = Assert.Single(unknownActor.Items);
            Assert.Equal("ThirdEntity", unknownActorItem.EntityType);
            Assert.Equal("Невідомо", unknownActorItem.ActorName);

            ActivityLogPageDto unfiltered = await queries.GetPageAsync(
                departmentId,
                false,
                new ActivityLogFilterDto(
                    DateOnly.MinValue,
                    DateOnly.MinValue,
                    Guid.Empty,
                    Guid.Empty,
                    " ",
                    " ",
                    " ",
                    Page: int.MaxValue));
            Assert.Equal(Math.Max(1, (int)Math.Ceiling(unfiltered.TotalCount / 50d)), unfiltered.Page);
            Assert.InRange(unfiltered.Items.Count, 0, 50);
            Assert.All(unfiltered.Sessions, _ => Assert.NotEqual(Guid.Empty, _.Id));
        }
        finally
        {
            await provider.DisposeAsync();
        }
    }
}
