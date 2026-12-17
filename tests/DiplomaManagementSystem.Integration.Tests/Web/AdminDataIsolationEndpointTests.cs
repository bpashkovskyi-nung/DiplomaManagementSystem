using System.Net;

using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class AdminDataIsolationEndpointTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Specialties_ForeignDepartment_HidesDetailsAndEdit()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        Guid admin = await IntegrationAdminHelper.CreateAdminUserAsync(provider);
        SecondDepartmentSeed other = await IntegrationDepartmentHelper.CreateSecondDepartmentWithAdminAndSessionAsync(provider, 2031);
        IntegrationScenario own = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IApplicationDbContext db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        Guid foreignSpecialty = await db.Specialties.Where(item => item.DepartmentId == other.DepartmentId)
            .Select(item => item.Id).SingleAsync();
        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, admin);

        using HttpResponseMessage ownResponse = await client.GetAsync($"/Admin/Specialties/Details/{own.SpecialtyId}");
        Assert.Equal(HttpStatusCode.OK, ownResponse.StatusCode);
        foreach (string action in new[] { "Details", "Edit", "Delete" })
        {
            using HttpResponseMessage response = await client.GetAsync($"/Admin/Specialties/{action}/{foreignSpecialty}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task ActivityLog_SearchAndSessionFilter_ShowsMatchingSessionEntries()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        Guid admin = await IntegrationAdminHelper.CreateAdminUserAsync(provider);
        IntegrationScenario own = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        SecondDepartmentSeed other = await IntegrationDepartmentHelper.CreateSecondDepartmentWithAdminAndSessionAsync(provider, 2032);
        string marker = Guid.NewGuid().ToString("N");
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IApplicationDbContext db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            foreach ((Guid session, string action) in new[] { (own.SessionId, marker + "Own"), (other.SessionId, marker + "Foreign") })
            {
                db.AuditLogs.Add(new AuditLog
                {
                    Id = Guid.NewGuid(),
                    EntityType = "Diploma",
                    EntityId = Guid.NewGuid(),
                    Action = action,
                    DefenceSessionId = session,
                    PerformedAt = DateTimeOffset.UtcNow,
                    PerformedById = admin,
                });
            }

            await db.SaveChangesAsync();
        }

        using HttpClient client = IntegrationTestWebClient.CreateClient(factory, admin);
        using HttpResponseMessage response = await client.GetAsync($"/Admin/ActivityLog?search={marker}&sessionId={own.SessionId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains(marker + "Own", html, StringComparison.Ordinal);
        Assert.DoesNotContain(marker + "Foreign", html, StringComparison.Ordinal);
        using HttpResponseMessage global = await client.GetAsync($"/Admin/ActivityLog?search={marker}");
        Assert.Equal(HttpStatusCode.OK, global.StatusCode);
        string globalHtml = WebUtility.HtmlDecode(await global.Content.ReadAsStringAsync());
        Assert.Contains(marker + "Own", globalHtml, StringComparison.Ordinal);
        Assert.Contains(marker + "Foreign", globalHtml, StringComparison.Ordinal);
    }
}
