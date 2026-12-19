using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class EmployeeReadSelectionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Progress_SelectsRequestedOrFirstSession(bool hasSessions, bool explicitSelection)
    {
        Guid actor = Guid.NewGuid();
        Guid first = Guid.NewGuid();
        Guid requested = Guid.NewGuid();
        IDepartmentProgressReportService service = DispatchProxy.Create<IDepartmentProgressReportService, ReportProxy>();
        ReportProxy proxy = (ReportProxy)(object)service;
        proxy.Actor = actor;
        proxy.First = first;
        proxy.HasSessions = hasSessions;
        ReportsController controller = new(service) { ControllerContext = Context(actor) };

        var result = Assert.IsType<ViewResult>(await controller.Progress(explicitSelection ? requested : null, CancellationToken.None));
        var model = Assert.IsType<DepartmentProgressReportPageViewModel>(result.Model);
        Guid? expected = explicitSelection ? requested : hasSessions ? first : null;
        Assert.Equal(expected, model.SelectedSessionId);
        Assert.Equal(expected, proxy.ReportSession);
        Assert.Equal(hasSessions ? 1 : 0, model.Sessions.Count);
    }

    [Fact]
    public async Task ReviewerStudents_PropagatesActorAndFilters()
    {
        Guid actor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        IReviewerDiplomaListService service = DispatchProxy.Create<IReviewerDiplomaListService, ReviewerProxy>();
        ReviewerProxy proxy = (ReviewerProxy)(object)service;
        proxy.Actor = actor;
        proxy.Reviewer = reviewer;
        ReviewerController controller = new(null!, service, null!) { ControllerContext = Context(actor) };

        var result = Assert.IsType<ViewResult>(await controller.Students(null, null, null, "query", CancellationToken.None, reviewerId: reviewer, sort: "name", descending: true));
        Assert.NotNull(result.Model);
        Assert.True(proxy.Called);
    }

    private static ControllerContext Context(Guid actor) => new()
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
        },
    };

    public class ReportProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid First { get; set; }
        public bool HasSessions { get; set; }
        public Guid? ReportSession { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(Actor, args![0]);
            if (method!.Name == nameof(IDepartmentProgressReportService.ListDepartmentSessionsAsync))
            {
                IReadOnlyList<(Guid SessionId, string Label)> sessions = HasSessions ? [(First, "Session")] : [];
                return Task.FromResult(sessions);
            }

            Assert.Equal(nameof(IDepartmentProgressReportService.GetReportAsync), method.Name);
            ReportSession = (Guid)args[1]!;
            return Task.FromResult<DepartmentProgressReportDto?>(new(ReportSession.Value, "Session", [], []));
        }
    }

    public class ReviewerProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Reviewer { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IReviewerDiplomaListService.GetListAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            var filter = Assert.IsType<DiplomaListFilterDto>(args[1]);
            Assert.Equal(Reviewer, filter.ReviewerId);
            Assert.Equal("query", filter.Search);
            Assert.Equal("name", filter.Sort);
            Assert.True(filter.Descending);
            Called = true;
            return Task.FromResult(new ReviewerDiplomaListPageDto([], filter, []));
        }
    }
}
