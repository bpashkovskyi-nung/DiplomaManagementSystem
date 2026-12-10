namespace DiplomaManagementSystem.Web.Areas.Admin.Models;

public sealed class AdminHomeViewModel
{
    public IReadOnlyList<DefenceSessionListItemViewModel> Sessions { get; init; } = [];
}
