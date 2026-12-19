using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Areas.Secretary.Models;
using DiplomaManagementSystem.Web.Tests.Mapping;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class SupervisorDetailsMappingTests
{
    [Theory]
    [InlineData(TopicVersionStatus.Approved, SupervisorAssignmentStatus.Confirmed, false, false)]
    [InlineData(TopicVersionStatus.PendingHead, SupervisorAssignmentStatus.Confirmed, true, true)]
    [InlineData(TopicVersionStatus.PendingHead, SupervisorAssignmentStatus.Pending, false, true)]
    public async Task Details_LatestTopicAndAssignment_ControlEditing(
        TopicVersionStatus status, SupervisorAssignmentStatus assignment, bool canEdit, bool showDraft)
    {
        Guid actor = Guid.NewGuid();
        DiplomaDetailsDto original = MapperTestFixtures.CreateDiplomaDetailsDto();
        SecretaryTopicVersionDto latest = original.History.TopicVersions[0] with
        {
            VersionNumber = 2,
            Title = "Нова тема",
            Status = status,
        };
        DiplomaDetailsDto details = original with
        {
            Assignments = original.Assignments with { SupervisorAssignmentStatus = assignment },
            History = original.History with { TopicVersions = [latest, original.History.TopicVersions[0]] },
        };
        var calls = new List<string>();
        T Create<T>(string name, object result) where T : class
        {
            T service = DispatchProxy.Create<T, ReadProxy>();
            ReadProxy proxy = (ReadProxy)(object)service;
            proxy.Handler = (method, args) =>
            {
                Assert.Equal(name, method.Name);
                Assert.Equal(actor, args![0]);
                Assert.Equal(details.Header.Id, args[1]);
                calls.Add(name);
                return result;
            };
            return service;
        }

        var reader = Create<ISupervisorDiplomaDetailsService>("GetDetailsAsync", Task.FromResult<DiplomaDetailsDto?>(details));
        var date = Create<IDefenceDateRequestService>("GetFormForSupervisorAsync", Task.FromResult<DefenceDateRequestFormDto?>(null));
        var timeline = Create<IDepartmentDiplomaReadService>("GetTimelineAsync", Task.FromResult<DepartmentDiplomaTimelineDto?>(null));
        SupervisorController controller = new(null!, null!, reader, null!, date, timeline,
            null!, null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
                },
            },
        };

        var view = Assert.IsType<ViewResult>(await controller.Details(details.Header.Id, CancellationToken.None));
        var model = Assert.IsType<DiplomaDetailsViewModel>(view.Model);
        Assert.Equal(canEdit, model.CanSupervisorEditTopic);
        Assert.Equal(showDraft ? "Нова тема" : null, model.SupervisorTopicDraft);
        Assert.Equal(3, calls.Count);
    }

    public class ReadProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object> Handler { get; set; } = null!;
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args) => Handler(targetMethod!, args);
    }
}
