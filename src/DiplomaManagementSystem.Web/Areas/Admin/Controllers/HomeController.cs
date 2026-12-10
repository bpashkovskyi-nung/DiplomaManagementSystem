using DiplomaManagementSystem.Application.Admin.DefenceSessions.Contracts;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Mapping;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Areas.Admin.Controllers;

public sealed class HomeController(IDefenceSessionService defenceSessionService) : AdminControllerBase(defenceSessionService)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        IReadOnlyList<DefenceSessionListItemDto> sessions = await DefenceSessionService.GetAllAsync(cancellationToken);

        return View(new AdminHomeViewModel
        {
            Sessions = sessions.Select(AdminDefenceSessionViewModelMapper.MapListItem).ToList(),
        });
    }
}
