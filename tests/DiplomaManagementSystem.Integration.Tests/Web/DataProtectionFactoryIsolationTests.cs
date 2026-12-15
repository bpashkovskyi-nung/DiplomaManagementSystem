using System.Net;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Notifications.Contracts;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace DiplomaManagementSystem.Integration.Tests.Web;

[Collection(nameof(IntegrationCollection))]
public sealed class DataProtectionFactoryIsolationTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Startup_CurrentSchema_AllowsRestrictedRuntimeRole()
    {
        Assert.SkipUnless(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DIPLOMA_INTEGRATION_PG")),
            "Role creation is restricted to the isolated Testcontainers database.");
        IntegrationTestGuards.RequireDatabase(fixture);

        string role = $"dp_test_{Guid.NewGuid():N}";
        string password = Guid.NewGuid().ToString("N");
        await using NpgsqlConnection admin = new(fixture.ConnectionString);
        await admin.OpenAsync();
        await using (DiplomaManagementSystemWebApplicationFactory setup = new(
                         fixture.ConnectionString, skipApplicationStartup: true))
        {
            _ = setup.Services; // Apply the key schema using the fixture owner.
        }

        await using NpgsqlCommand command = admin.CreateCommand();
        command.CommandText = $"CREATE ROLE {role} LOGIN PASSWORD '{password}'";
        await command.ExecuteNonQueryAsync();
        try
        {
            command.CommandText = $"""
                GRANT USAGE ON SCHEMA public TO {role};
                GRANT SELECT ON public."__DataProtectionMigrationsHistory" TO {role};
                GRANT SELECT ON public."DataProtectionKeys" TO {role};
                """;
            await command.ExecuteNonQueryAsync();
            NpgsqlConnectionStringBuilder runtime = new(fixture.ConnectionString)
            {
                Username = role,
                Password = password,
                Pooling = false,
            };
            await AssertWritePermissionRequiredAsync(runtime.ConnectionString);
            command.CommandText = $"GRANT INSERT ON public.\"DataProtectionKeys\" TO {role}";
            await command.ExecuteNonQueryAsync();
            await AssertWritePermissionRequiredAsync(runtime.ConnectionString);
            command.CommandText = $"GRANT USAGE ON SEQUENCE public.\"DataProtectionKeys_Id_seq\" TO {role}";
            await command.ExecuteNonQueryAsync();
            NpgsqlConnectionStringBuilder readOnly = new(runtime.ConnectionString)
            {
                Options = "-c default_transaction_read_only=on",
            };
            await AssertWritePermissionRequiredAsync(readOnly.ConnectionString);
            await using DiplomaManagementSystemWebApplicationFactory first = new(
                runtime.ConnectionString, enableCookieTestEndpoints: true, skipApplicationStartup: true);
            await using DiplomaManagementSystemWebApplicationFactory second = new(
                runtime.ConnectionString, enableCookieTestEndpoints: true, skipApplicationStartup: true);
            WebApplicationFactoryClientOptions options = new()
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = false,
            };
            using HttpClient firstClient = first.CreateClient(options);
            using HttpClient secondClient = second.CreateClient(options);
            string cookie = await GetCookieAsync(firstClient, "/__test/cookie/sign-in");
            using HttpResponseMessage accepted = await SendAsync(secondClient, "/__test/cookie/check", cookie);
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            Assert.Equal("test-user", await accepted.Content.ReadAsStringAsync());
        }
        finally
        {
            command.CommandText = $"DROP OWNED BY {role}; DROP ROLE {role};";
            await command.ExecuteNonQueryAsync();
        }
    }

    private static async Task AssertWritePermissionRequiredAsync(string connectionString)
    {
        await using DiplomaManagementSystemWebApplicationFactory factory = new(
            connectionString, skipApplicationStartup: true);
        Exception error = Assert.ThrowsAny<Exception>(() => _ = factory.Services);
        Assert.Contains("The Data Protection database role cannot write or rotate keys.", error.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cookie_IndependentWebHostsShareDatabaseKeysAndHonorExpiryAndLogout()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using DiplomaManagementSystemWebApplicationFactory first = new(
            fixture.ConnectionString, enableCookieTestEndpoints: true);
        await using DiplomaManagementSystemWebApplicationFactory second = new(
            fixture.ConnectionString, enableCookieTestEndpoints: true);

        Assert.IsType<IntegrationTestEmailSender>(first.Services.GetRequiredService<IEmailSender>());
        Assert.IsType<IntegrationTestEmailSender>(second.Services.GetRequiredService<IEmailSender>());
        Assert.NotSame(first.Services, second.Services);

        WebApplicationFactoryClientOptions options = new()
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false
        };
        using HttpClient firstClient = first.CreateClient(options);
        using HttpClient secondClient = second.CreateClient(options);
        string cookie = await GetCookieAsync(firstClient, "/__test/cookie/sign-in");
        using HttpResponseMessage accepted = await SendAsync(secondClient, "/__test/cookie/check", cookie);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal("test-user", await accepted.Content.ReadAsStringAsync());

        string expired = await GetCookieAsync(firstClient, "/__test/cookie/expired");
        using HttpResponseMessage rejected = await SendAsync(secondClient, "/__test/cookie/check", expired);
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        using HttpResponseMessage logout = await SendAsync(secondClient, "/__test/cookie/logout", cookie);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        Assert.StartsWith(".AspNetCore.Identity.Application=;", Assert.Single(logout.Headers.GetValues("Set-Cookie")),
            StringComparison.Ordinal);
        using HttpResponseMessage afterLogout = await SendAsync(secondClient, "/__test/cookie/check", null);
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);

        await using NpgsqlConnection connection = new(fixture.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand command = new("SELECT count(*) FROM public.\"DataProtectionKeys\"", connection);
        Assert.True(Convert.ToInt64(await command.ExecuteScalarAsync()) > 0);
    }

    private static async Task<string> GetCookieAsync(HttpClient client, string path)
    {
        using HttpResponseMessage response = await SendAsync(client, path, null);
        response.EnsureSuccessStatusCode();
        return Assert.Single(response.Headers.GetValues("Set-Cookie")).Split(';')[0];
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string? cookie)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, path);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await client.SendAsync(request);
    }
}

public sealed class DataProtectionStartupFailureTests
{
    [Fact]
    public async Task Startup_UnavailableDatabase_FailsClosed()
    {
        await using DiplomaManagementSystemWebApplicationFactory factory = new(
            "Host=127.0.0.1;Port=1;Database=unavailable;Username=test;Timeout=1;Pooling=false");
        Exception error = Assert.ThrowsAny<Exception>(() => _ = factory.Services);
        Assert.Contains("The existing Data Protection database is unavailable.", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WebFactory_WithoutDatabase_UsesIsolatedRepositoryAndTestSender()
    {
        await using DiplomaManagementSystemWebApplicationFactory factory = new(
            "Host=localhost;Database=test;Username=test", skipDatabaseStartup: true);
        IEmailSender sender = factory.Services.GetRequiredService<IEmailSender>();
        IntegrationTestEmailSender testSender = Assert.IsType<IntegrationTestEmailSender>(sender);
        EmailMessage message = new(["factory-test@example.invalid"], "Test", "In-memory only.");
        await sender.SendAsync(message);
        Assert.Equal(message, Assert.Single(testSender.Messages));
    }
}

internal sealed class CookieTestStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, nextMiddleware) =>
        {
            string path = context.Request.Path.Value ?? "";
            if (path is "/__test/cookie/sign-in" or "/__test/cookie/expired")
            {
                DateTimeOffset now = DateTimeOffset.UtcNow;
                bool expired = path.EndsWith("/expired", StringComparison.Ordinal);
                ClaimsPrincipal principal = new(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                     new Claim(ClaimTypes.Name, "test-user")], IdentityConstants.ApplicationScheme));
                await context.SignInAsync(IdentityConstants.ApplicationScheme, principal, new AuthenticationProperties
                {
                    IsPersistent = true,
                    IssuedUtc = expired ? now.AddMinutes(-20) : now,
                    ExpiresUtc = expired ? now.AddMinutes(-10) : now.AddMinutes(10)
                });
                return;
            }

            if (path == "/__test/cookie/check")
            {
                AuthenticateResult result = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
                if (!result.Succeeded)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }

                await context.Response.WriteAsync(result.Principal?.Identity?.Name ?? "");
                return;
            }

            if (path == "/__test/cookie/logout")
            {
                await context.SignOutAsync(IdentityConstants.ApplicationScheme);
                return;
            }

            await nextMiddleware(context);
        });
        next(app);
    };
}
