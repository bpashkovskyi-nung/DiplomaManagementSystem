using System.Reflection;

using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Admin.Controllers;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class DefenceSessionFormMappingTests
{
    [Fact]
    public void Create_DefaultsToCurrentYearAndBachelor()
    {
        int firstYear = DateTime.UtcNow.Year;
        ViewResult result = Assert.IsType<ViewResult>(new DefenceSessionsController(null!, null!).Create());
        int lastYear = DateTime.UtcNow.Year;
        DefenceSessionFormViewModel model = Assert.IsType<DefenceSessionFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.InRange(model.Year, firstYear, lastYear);
        Assert.Equal(DefenceSessionType.Bachelor, model.Type);
        Assert.Null(model.Id);
    }

    [Fact]
    public async Task Edit_ExistingSession_MapsPersistedForm()
    {
        Guid id = Guid.NewGuid();
        IDefenceSessionService service = DispatchProxy.Create<IDefenceSessionService, SessionFormProxy>();
        ((SessionFormProxy)(object)service).Form = new(id, 2025, DefenceSessionType.Bachelor, 2);

        ViewResult result = Assert.IsType<ViewResult>(await new DefenceSessionsController(service, null!).Edit(id, CancellationToken.None));
        DefenceSessionFormViewModel model = Assert.IsType<DefenceSessionFormViewModel>(result.Model);

        Assert.Equal("Form", result.ViewName);
        Assert.Equal(id, model.Id);
        Assert.Equal(2025, model.Year);
        Assert.Equal(DefenceSessionType.Bachelor, model.Type);
        Assert.Equal(2, model.Semester);
    }

    public class SessionFormProxy : DispatchProxy
    {
        public DefenceSessionFormDto? Form { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IDefenceSessionService.GetForEditAsync) && Equals(args?[0], Form?.Id))
            {
                return Task.FromResult(Form);
            }

            throw new NotSupportedException();
        }
    }
}
