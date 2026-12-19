using DiplomaManagementSystem.Application.Admin.ActivityLog.Dtos;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Infrastructure;

public sealed class AuditLogQueryScopeTests
{
    [Fact]
    public async Task GetPageAsync_FiltersDatesActorSessionAndSearch()
    {
        using ApplicationDbContext db = CreateContext();
        Guid department = Guid.NewGuid();
        Guid actor = Guid.NewGuid();
        DefenceSession session = new() { Id = Guid.NewGuid(), DepartmentId = department };
        db.DefenceSessions.Add(session);
        db.Users.Add(new ApplicationUser { Id = actor, FullName = "Search Person", UserName = "test" });
        DateTimeOffset day = DateTimeOffset.UnixEpoch.AddDays(10);
        AuditLog match = Log(day, actor, session.Id, "Update");
        db.AuditLogs.AddRange(match, Log(day.AddDays(-1), actor, session.Id, "Update"),
            Log(day, Guid.NewGuid(), session.Id, "Update"), Log(day, actor, Guid.NewGuid(), "Update"),
            Log(day, actor, session.Id, "Delete"), Log(day.AddDays(1), actor, session.Id, "Update"));
        await db.SaveChangesAsync();
        AuditLogQueries queries = new(db);
        DateOnly date = DateOnly.FromDateTime(day.UtcDateTime);

        ActivityLogPageDto page = await queries.GetPageAsync(department, false,
            new ActivityLogFilterDto(date, date, session.Id, actor, "Update", "Diploma", " Search Person "));

        Assert.Equal(6, page.TotalAuditRows);
        Assert.Equal(1, page.TotalCount);
        Assert.Equal(match.Id, Assert.Single(page.Items).Id);
        Assert.Equal("Search Person", page.Items[0].ActorName);
        Assert.Equal(actor, Assert.Single(page.Actors).Id);
        Assert.Equal(session.Id, Assert.Single(page.Sessions).Id);
        Assert.Equal("Update", Assert.Single(page.Actions));
    }

    [Fact]
    public async Task GetPageAsync_MissingReferencesAndOutOfRangePage_PreservesHistoryAndClampsPage()
    {
        using ApplicationDbContext db = CreateContext();
        DateTimeOffset start = DateTimeOffset.UnixEpoch;
        for (int i = 0; i < 51; i++)
        {
            AuditLog log = Log(start.AddMinutes(i), null, null, "Change");
            log.ActorNameSnapshot = "Former actor";
            db.AuditLogs.Add(log);
        }
        await db.SaveChangesAsync();
        AuditLogQueries queries = new(db);

        ActivityLogPageDto page = await queries.GetPageAsync(Guid.NewGuid(), false, new(Page: 100));
        Assert.Equal(2, page.Page);
        Assert.Equal(51, page.TotalCount);
        ActivityLogItemDto item = Assert.Single(page.Items);
        Assert.Equal("Former actor", item.ActorName);
        Assert.Null(item.ActorEmail);
        Assert.Null(item.SessionLabel);
        Assert.Empty(page.Actors);
        Assert.Empty(page.Sessions);
        Assert.Equal(1, (await queries.GetPageAsync(Guid.Empty, false, new(Page: -1))).Page);
    }

    private static ApplicationDbContext CreateContext() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static AuditLog Log(DateTimeOffset at, Guid? actor, Guid? session, string action) =>
        new()
        {
            Id = Guid.NewGuid(),
            EntityId = Guid.NewGuid(),
            EntityType = "Diploma",
            Action = action,
            PerformedAt = at,
            PerformedById = actor,
            DefenceSessionId = session,
        };
}
