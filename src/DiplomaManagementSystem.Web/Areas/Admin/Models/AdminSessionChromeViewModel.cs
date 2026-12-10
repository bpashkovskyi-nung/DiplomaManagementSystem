namespace DiplomaManagementSystem.Web.Areas.Admin.Models;

public sealed class AdminSessionChromeViewModel
{
    public Guid DefenceSessionId { get; init; }

    public string SessionLabel { get; init; } = string.Empty;

    public string ActiveTab { get; init; } = AdminSessionTabs.Overview;
}

public static class AdminSessionTabs
{
    public const string Overview = "overview";

    public const string Students = "students";

    public const string Statuses = "statuses";

    public const string Groups = "groups";

    public const string Roles = "roles";

    public const string Limits = "limits";
}
