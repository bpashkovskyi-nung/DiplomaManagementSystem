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

namespace DiplomaManagementSystem.Integration.Tests.Web;

public sealed class DataProtectionFactoryIsolationTests
{
    [Fact]
    public async Task Cookie_IndependentWebHostsShareKeysAndHonorExpiryAndLogout()
    {
        string ring = Path.Combine(
            OperatingSystem.IsWindows()
                ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                : Path.GetTempPath(),
            $"diploma-shared-dp-{Guid.NewGuid():N}");
        try
        {
            await using DiplomaManagementSystemWebApplicationFactory first = new(
                "Host=localhost;Database=test;Username=test", true, ring, true);
            await using DiplomaManagementSystemWebApplicationFactory second = new(
                "Host=localhost;Database=test;Username=test", true, ring, true);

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
            string deletion = Assert.Single(logout.Headers.GetValues("Set-Cookie"));
            Assert.StartsWith(".AspNetCore.Identity.Application=;", deletion, StringComparison.Ordinal);
            using HttpResponseMessage afterLogout = await SendAsync(secondClient, "/__test/cookie/check", null);
            Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
        }
        finally
        {
            if (Directory.Exists(ring))
            {
                Directory.Delete(ring, recursive: true);
            }
        }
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

    [Fact]
    public async Task WebFactory_StartupUsesIsolatedKeyRingAndTestSender()
    {
        string keyRingPath;
        await using (DiplomaManagementSystemWebApplicationFactory factory =
                     new("Host=localhost;Database=test;Username=test", skipDatabaseStartup: true))
        {
            keyRingPath = factory.KeyRingPath;
            IEmailSender sender = factory.Services.GetRequiredService<IEmailSender>();
            IntegrationTestEmailSender testSender = Assert.IsType<IntegrationTestEmailSender>(sender);
            Assert.NotEmpty(Directory.GetFiles(keyRingPath, "key-*.xml"));

            EmailMessage message = new(["factory-test@example.invalid"], "Test", "In-memory only.");
            await sender.SendAsync(message);
            Assert.Equal(message, Assert.Single(testSender.Messages));
        }

        Assert.False(Directory.Exists(keyRingPath));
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
