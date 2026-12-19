using System.Reflection;

using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Web.Secretary;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class SecretarySessionCookieTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SetSelectedSessionAsync_OnlyAuthorized_WritesSecureCookie(bool allowed)
    {
        Guid actor = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        ISecretaryAccessService access = DispatchProxy.Create<ISecretaryAccessService, AccessProxy>();
        AccessProxy proxy = (AccessProxy)(object)access;
        proxy.Actor = actor;
        proxy.Session = session;
        proxy.Allowed = allowed;
        SecretaryOptions options = new();
        SecretarySessionService service = new(Options.Create(options), access);
        DefaultHttpContext http = new();
        http.Request.Scheme = "https";

        if (!allowed)
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SetSelectedSessionAsync(http, actor, session));
            Assert.False(http.Response.Headers.ContainsKey("Set-Cookie"));
            return;
        }

        await service.SetSelectedSessionAsync(http, actor, session);
        string cookie = http.Response.Headers.SetCookie.ToString();
        Assert.Contains(session.ToString(), cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    public class AccessProxy : DispatchProxy
    {
        public Guid Actor { get; set; }

        public Guid Session { get; set; }

        public bool Allowed { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(ISecretaryAccessService.CanAccessSessionAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Equal(Session, args[1]);
            return Task.FromResult(Allowed);
        }
    }
}
