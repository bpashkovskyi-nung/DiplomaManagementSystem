using System.Security.Claims;

using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class SessionProgressDetailsDisplayTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Details_SessionLookup_MapsTimelineOrReturnsNotFound(bool exists)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        Reader reader = new(new DepartmentDiplomaTimelineDto(
            diploma, session, "Студент", "student@example.invalid", "Група", "ignored", [],
            new StudentWorkflowProgressDto([], 0, 0, 0, null)));
        FakeSessionService sessions = new()
        {
            Session = exists ? new DefenceSessionFormDto(session, 2026, DefenceSessionType.Bachelor, 2) : null,
        };
        SessionProgressController controller = new(sessions, null!, reader)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
                },
            },
        };

        IActionResult result = await controller.Details(diploma);
        Assert.Equal((actor, diploma), reader.Request);
        if (!exists)
        {
            Assert.IsType<NotFoundResult>(result);
            return;
        }

        DepartmentDiplomaTimelineViewModel model = Assert.IsType<DepartmentDiplomaTimelineViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(diploma, model.Id);
        Assert.Equal("Студент", model.StudentFullName);
        Assert.Equal(session, controller.ViewData["DefenceSessionId"]);
        Assert.False(string.IsNullOrEmpty(model.SessionLabel));
    }

    private sealed class Reader(DepartmentDiplomaTimelineDto timeline) : IDepartmentDiplomaReadService
    {
        public (Guid, Guid)? Request { get; private set; }
        public Task<DepartmentDiplomaTimelineDto?> GetTimelineAsync(Guid employeeId, Guid diplomaId, CancellationToken cancellationToken = default)
        {
            Request = (employeeId, diplomaId);
            return Task.FromResult<DepartmentDiplomaTimelineDto?>(timeline);
        }
    }

    private sealed class FakeSessionService : IDefenceSessionService
    {
        public DefenceSessionFormDto? Session { get; init; }
        public Task<IReadOnlyList<DefenceSessionListItemDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DefenceSessionListItemDto>>([]);
        public Task<DefenceSessionDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DefenceSessionDetailsDto?>(null);
        public Task<DefenceSessionFormDto?> GetForEditAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Session);
        public Task<Guid> CreateAsync(DefenceSessionFormDto form, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.NewGuid());
        public Task UpdateAsync(Guid id, DefenceSessionFormDto form, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ArchiveAsync(Guid id, Guid performedById, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

}
