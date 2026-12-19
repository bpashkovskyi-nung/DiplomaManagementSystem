using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.Areas.Secretary.Controllers;
using DiplomaManagementSystem.Web.Secretary;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class AdmittedReportAccessTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Report_WhenSessionUnavailable_NeverQueriesOrExports(bool csv, bool selected)
    {
        Services services = new() { Session = selected ? Guid.NewGuid() : null };
        ReportsController controller = Create(services);

        IActionResult result = csv
            ? await controller.AdmittedCsv(CancellationToken.None)
            : await controller.Admitted(CancellationToken.None);

        RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Select", redirect.ActionName);
        Assert.Equal("Session", redirect.ControllerName);
        Assert.False(services.ReportCalled);
        Assert.Equal(selected, services.AccessChecked);
    }

    [Fact]
    public async Task Report_WhenMissing_RedirectsToSessionSelection()
    {
        Services services = new() { Session = Guid.NewGuid(), Allowed = true };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await Create(services).Admitted(CancellationToken.None));
        Assert.True(services.ReportCalled);
        Assert.Equal("Select", result.ActionName);
    }

    [Fact]
    public async Task Csv_WhenAuthorized_ReturnsExportForSelectedSession()
    {
        Services services = new() { Session = Guid.NewGuid(), Allowed = true };
        FileContentResult result = Assert.IsType<FileContentResult>(
            await Create(services).AdmittedCsv(CancellationToken.None));
        Assert.True(services.ReportCalled);
        Assert.Equal("text/csv", result.ContentType);
        Assert.Equal("admitted-report.csv", result.FileDownloadName);
        Assert.Equal(new byte[] { 1, 2 }, result.FileContents);
    }

    private static ReportsController Create(Services services) => new(services, services, services)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, services.UserId.ToString())], "test")),
            },
        },
    };

    private sealed class Services : ISecretarySessionService, ISecretaryAccessService, IAdmittedReportService
    {
        public Guid UserId { get; } = Guid.NewGuid();
        public Guid? Session { get; init; }
        public bool Allowed { get; init; }
        public bool AccessChecked { get; private set; }
        public bool ReportCalled { get; private set; }
        public Guid? GetSelectedSessionId(HttpContext context) => Session;
        public Task SetSelectedSessionAsync(HttpContext context, Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default)
        {
            Assert.Equal(UserId, userId);
            Assert.Equal(Session, defenceSessionId);
            AccessChecked = true;
            return Task.FromResult(Allowed);
        }
        public Task<AdmittedReportDto?> GetReportAsync(Guid sessionId, CancellationToken cancellationToken = default)
        {
            Assert.Equal(Session, sessionId);
            ReportCalled = true;
            return Task.FromResult<AdmittedReportDto?>(null);
        }
        public Task<byte[]> ExportCsvAsync(Guid sessionId, CancellationToken cancellationToken = default)
        {
            Assert.Equal(Session, sessionId);
            ReportCalled = true;
            return Task.FromResult(new byte[] { 1, 2 });
        }
    }
}
