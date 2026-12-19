using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class SupervisorListFilterTests
{
    [Fact]
    public async Task Students_Filter_PropagatesActorAndSelectionToReadService()
    {
        Guid actor = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        ISupervisorDiplomaListService service = DispatchProxy.Create<ISupervisorDiplomaListService, ListProxy>();
        ListProxy proxy = (ListProxy)(object)service;
        proxy.Actor = actor;
        proxy.Supervisor = supervisor;
        proxy.Reviewer = reviewer;
        SupervisorController controller = new(null!, service, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
                },
            },
        };

        ViewResult view = Assert.IsType<ViewResult>(await controller.Students(null, null, null, "test",
            CancellationToken.None, supervisor, reviewer, "name", true));
        Assert.NotNull(view.Model);
        Assert.True(proxy.Called);
    }

    public class ListProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Supervisor { get; set; }
        public Guid Reviewer { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(ISupervisorDiplomaListService.GetListAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            DiplomaListFilterDto filter = Assert.IsType<DiplomaListFilterDto>(args[1]);
            Assert.Equal(Supervisor, filter.SupervisorId);
            Assert.Equal(Reviewer, filter.ReviewerId);
            Assert.Equal("test", filter.Search);
            Assert.Equal("name", filter.Sort);
            Assert.True(filter.Descending);
            Called = true;
            return Task.FromResult(new SupervisorDiplomaListPageDto([], filter, []));
        }
    }
}
