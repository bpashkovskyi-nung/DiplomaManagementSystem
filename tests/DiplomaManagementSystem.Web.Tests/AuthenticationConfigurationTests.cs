using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests;

public sealed class AuthenticationConfigurationTests
{
    [Theory]
    [InlineData(null, null, false)]
    [InlineData("client", " ", false)]
    [InlineData(" ", "secret", false)]
    [InlineData("client", "secret", true)]
    public void AddGoogleAuthentication_Configuration_SelectsExpectedChallengeScheme(
        string? clientId, string? clientSecret, bool configured)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Authentication:Google:ClientId"] = clientId,
                ["Authentication:Google:ClientSecret"] = clientSecret,
            }).Build();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddGoogleAuthentication(configuration);
        using ServiceProvider provider = services.BuildServiceProvider();

        AuthenticationOptions authentication = provider.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
        Assert.Equal(CookieAuthenticationDefaults.AuthenticationScheme, authentication.DefaultScheme);
        Assert.Equal(configured ? GoogleDefaults.AuthenticationScheme : CookieAuthenticationDefaults.AuthenticationScheme,
            authentication.DefaultChallengeScheme);
        CookieAuthenticationOptions cookie = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        Assert.Equal("/Account/Login", cookie.LoginPath.Value);
        Assert.Equal("/Account/AccessDenied", cookie.AccessDeniedPath.Value);
        Assert.Equal(configured, authentication.SchemeMap.ContainsKey(GoogleDefaults.AuthenticationScheme));
        if (configured)
        {
            GoogleOptions google = provider.GetRequiredService<IOptionsMonitor<GoogleOptions>>()
                .Get(GoogleDefaults.AuthenticationScheme);
            Assert.Equal(clientId, google.ClientId);
            Assert.True(google.SaveTokens);
            Assert.NotNull(google.Events.OnTicketReceived);
        }
    }
}
