using DiplomaManagementSystem.Web.Areas.Secretary.Models;

namespace DiplomaManagementSystem.Web.Areas.Admin.Models;

public sealed class AdminSessionDiplomasViewModel
{
    public Guid DefenceSessionId { get; init; }

    public string SessionLabel { get; init; } = string.Empty;

    public DiplomaListViewModel List { get; init; } = new();
}
