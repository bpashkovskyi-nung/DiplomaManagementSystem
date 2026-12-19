using System.Security.Claims;

using DiplomaManagementSystem.Application;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.AdminPreview;
using DiplomaManagementSystem.Web.Models.Shared;
using DiplomaManagementSystem.Web.Secretary;
using DiplomaManagementSystem.Web.ViewComponents;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class SecretaryNavAccessTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invoke_SecretaryAccess_ControlsNavigationAndSessionLookup(bool allowed)
    {
        Guid id = Guid.NewGuid();
        Access access = new(id, allowed);
        Session session = new();
        SecretaryNavViewComponent component = new(access, session, null!,
            new AdminPreviewService(Options.Create(new FeatureFlagsOptions())))
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "test")),
                    },
                },
            },
        };

        var result = await component.InvokeAsync();
        Assert.True(access.Called);
        Assert.Equal(allowed, session.Called);
        if (allowed)
        {
            var model = Assert.IsType<SecretaryNavViewModel>(Assert.IsType<ViewViewComponentResult>(result).ViewData!.Model);
            Assert.Equal(SecretaryPageTitles.Works, model.WorksLabel);
        }
        else
        {
            Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(result).Content);
        }
    }

    private sealed class Session : ISecretarySessionService
    {
        public bool Called { get; private set; }
        public Guid? GetSelectedSessionId(HttpContext httpContext) { Called = true; return null; }
        public Task SetSelectedSessionAsync(HttpContext httpContext, Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Access(Guid expected, bool allowed) : ISecretaryAccessService
    {
        public bool Called { get; private set; }
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            Assert.Equal(expected, userId);
            Called = true;
            return Task.FromResult(allowed);
        }
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
